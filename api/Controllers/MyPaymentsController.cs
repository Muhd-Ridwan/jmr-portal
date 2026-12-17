using api.Data;
using api.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.RateLimiting;
using Npgsql;

namespace api.Controllers;

[ApiController]
[Route("api/my")]
[Authorize(Roles = "user")]
public class MyPaymentsController(AppDbContext db, PaymentCalculator calculator, PaymentConfirmer confirmer, ToyyibPayClient toyyibPay, IOptions<ToyyibPayOptions> options, ILogger<MyPaymentsController> logger) : ControllerBase
{
    [HttpGet("payable")]
    public async Task<IActionResult> Payable(CancellationToken ct)
    {
        var parent = await MeAsync(ct);
        return parent is null ? Forbid() : Ok(await calculator.GetPayableAsync(parent.Id, ct));
    }

    [HttpPost("quote")]
    public async Task<IActionResult> Quote(QuoteRequest request, CancellationToken ct)
    {
        var parent = await MeAsync(ct);
        if (parent is null) return Forbid();

        var quote = await calculator.QuoteAsync(parent.Id, request.Items, ct);
        return quote is null ? BadRequest(new { code = "invalid_selection" }) : Ok(quote);
    }

    [HttpPost("payments/online")]
    public async Task<IActionResult> PayOnline(StartOnlinePaymentRequest request, CancellationToken ct)
    {
        if (request.RequestId == Guid.Empty) return BadRequest(new { code = "invalid_request" });

        var parent = await MeAsync(ct);
        if (parent is null) return Forbid();

        // 1. Seen this request before ? (Double click, retry)
        var existing = await FindAsync(request.RequestId, ct);
        if (existing is not null) return Repeat(existing, parent.Id);

        var quote = await calculator.QuoteAsync(parent.Id, request.Items, ct);
        if (quote is null) return BadRequest(new { code = "invalid_selection" });
        if (quote.Fees.Count == 0 && quote.Registrations.Count == 0) return Conflict(new { code = "nothing_to_pay" });
        if (quote.Total != request.ExpectedTotal) return Conflict(new { code = "total_changed" });

        // 2. Save as Pending Before calling ToyyibPay. So it holds the months.
        var session = new PaymentSession
        {
            ParentId = parent.Id,
            TotalAmount = quote.Total,
            Method = PaymentMethod.BankTransfer,
            Status = PaymentStatus.Pending,
            RequestId = request.RequestId,
            Reference = PaymentReference.New(),
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            CreatedByUserId = parent.UserId,
            Fees = quote.Fees.Select(f => new FeePayment
            {
                ChildServiceId = f.ChildServiceId,
                Month = f.Month,
                Amount = f.Amount,
            }).ToList(),
            Registrations = quote.Registrations.Select(r => new RegistrationPayment
            {
                ChildServiceId = r.ChildServiceId,
                Amount = r.Amount,
            }).ToList(),
        };
        db.PaymentSessions.Add(session);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another click got in first.
            db.ChangeTracker.Clear();
            var saved = await FindAsync(request.RequestId, ct);
            return saved is not null ? Repeat(saved, parent.Id) : Conflict(new { code = "already_paid" });
        }

        // 3. Only click that saved gets here, so only one bill i smade.
        // No "ct": Finish this even if the parent closes the page.
        try
        {
            var email = string.IsNullOrEmpty(parent.User.Email) ? options.Value.PayerEmail : parent.User.Email;
            session.ProviderBillCode = await toyyibPay.CreateBillAsync(new NewBill(
                session.Reference, BillText.Title(quote), BillText.Describe(session.Reference, quote), session.TotalAmount, parent.User.Name, email, LocalPhone(parent.User.PhoneNumber), session.ExpiresAt!.Value), CancellationToken.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogError(ex, "createBill failed for {Reference}", session.Reference);

            // No bill, so release the months.
            session.Status = PaymentStatus.Failed;
            session.Fees.ForEach(f => f.IsVoided = true);
            session.Registrations.ForEach(r => r.IsVoided = true);
            await db.SaveChangesAsync();
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { code = "gateway_unavailable" });
        }
        
        await db.SaveChangesAsync();
        return Ok(Started(session));
    }

    [HttpGet("payments")]
    public async Task<IActionResult> History(CancellationToken ct)
    {
        var parent = await MeAsync(ct);
        if (parent is null) return Forbid();

        var rows = await Project(db.PaymentSessions.AsNoTracking()
            .Where(s => s.ParentId == parent.Id)
            .OrderByDescending(s => s.CreatedAt)
            .Take(50))
            .ToListAsync(ct);

        return Ok(rows.Select(ToDto));
    }

    [HttpGet("payments/{reference}")]
    public async Task<IActionResult> One(string reference, CancellationToken ct)
    {
        var parent = await MeAsync(ct);
        if (parent is null) return Forbid();

        // Filtering on ParentId as well means another parent's reference is simply not found.
        var row = await Project(db.PaymentSessions.AsNoTracking()
                .Where(s => s.ParentId == parent.Id && s.Reference == reference))
            .FirstOrDefaultAsync(ct);

        return row is null ? NotFound() : Ok(ToDto(row));
    }

    // THE RESULT PAGE CALL THIS. IT ASKS TOYYIB PAY ITSELF SO IT DOES NOT DEPEND ON THE CALLBACK ARRIVING
    [HttpPost("payments/{reference}/check")]
    [EnableRateLimiting("check")]
    public async Task<IActionResult> Check(string reference, CancellationToken ct)
    {
        var parent = await MeAsync(ct);
        if (parent is null) return Forbid();

        var session = await db.PaymentSessions.AsNoTracking()
            .FirstOrDefaultAsync(s => s.ParentId == parent.Id && s.Reference == reference, ct);
        if (session is null) return NotFound();

        // ONLY UNFINISHED ONLINE PAYMENT THAT HAS A BILL CAN BE ASKED ABOUT.
        if (session.Status == PaymentStatus.Pending && session.Method == PaymentMethod.BankTransfer && session.ProviderBillCode is not null)
        {
            var result = await confirmer.ConfirmAsync(session, null, null, ct);

            if (result.Outcome is "gateway_unavailable" or "amount_mismatch")
                logger.LogWarning("Check of {Reference}: {Outcome} {Note}", reference, result.Outcome, result.Note);
        }

        return await One(reference, ct);
    }

    private async Task<Parent?> MeAsync(CancellationToken ct)
    {
        if (!int.TryParse(User.FindFirst("sub")?.Value, out var userId)) return null;

        return await db.Parents.AsNoTracking().Include(p => p.User)
            .FirstOrDefaultAsync(p => p.UserId == userId && p.IsActive, ct);
    }

    private Task<PaymentSession?> FindAsync(Guid requestId, CancellationToken ct) => db.PaymentSessions.AsNoTracking().FirstOrDefaultAsync(p => p.RequestId == requestId, ct);

    private IActionResult Repeat(PaymentSession s, int parentId)
    {
        if (s.ParentId != parentId || s.Method != PaymentMethod.BankTransfer) return Conflict(new { code = "request_id_reused" });
        if (s.Status != PaymentStatus.Pending) return Conflict(new { code = "already_finished" });
        if (s.ProviderBillCode is null) return Conflict(new { code = "still_preparing" });
        return Ok(Started(s));
    }

    private OnlinePaymentStarted Started(PaymentSession s) => new(s.Reference, s.TotalAmount, new Uri(new Uri(options.Value.BaseUrl), s.ProviderBillCode!).ToString());

    // +60123456789 becomes 0123456789. [3..] means "from the 4th character to the end".
    private static string LocalPhone(string? phone) => phone is null ? "" : phone.StartsWith("+60") ? "0" + phone[3..] : phone.TrimStart('+');

    private record PaymentRow(
        string Reference, PaymentStatus Status, PaymentMethod Method, decimal Total, DateTime CreatedAt, DateTime? PaidAt, DateTime? ExpiresAt, string? BillCode, List<MyPaymentLine> Fees, List<MyPaymentLine> Registrations);

    // Show every line, even voided ones so a failed try still shows what it was for.
    private static IQueryable<PaymentRow> Project(IQueryable<PaymentSession> sessions) =>
        sessions.Select(s => new PaymentRow(
            s.Reference, s.Status, s.Method, s.TotalAmount, s.CreatedAt, s.PaidAt, s.ExpiresAt, s.ProviderBillCode,
            s.Fees.OrderBy(f => f.Month)
                .Select(f => new MyPaymentLine(f.ChildService.Child.Name, f.ChildService.ServiceType.Name, f.Month, f.Amount))
            .ToList(),
            s.Registrations
                .Select(r => new MyPaymentLine(r.ChildService.Child.Name, r.ChildService.ServiceType.Name, null, r.Amount))
            .ToList()));

    private MyPayment ToDto(PaymentRow r)
    {
        var canContinue = r.Status == PaymentStatus.Pending && r.BillCode is not null && r.ExpiresAt > DateTime.UtcNow;

        return new MyPayment(
            r.Reference, r.Status.ToString(), r.Method.ToString(), r.Total, r.CreatedAt, r.PaidAt, r.ExpiresAt,
            canContinue ? new Uri(new Uri(options.Value.BaseUrl), r.BillCode!).ToString() : null,
            r.Fees.Concat(r.Registrations).ToList());
    }

}
