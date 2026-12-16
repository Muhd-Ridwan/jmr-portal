using api.Data;
using api.Payments;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace api.Controllers;

[ApiController]
[Route("api/parents/{parentId:int}")]
[Authorize(Roles = "superadmin,admin")]
public class AdminPaymentsController(PaymentCalculator calculator, AppDbContext db): ControllerBase
{
    [HttpGet("payable")]
    public async Task<IActionResult> Payable(int parentId, CancellationToken ct) => Ok(await calculator.GetPayableAsync(parentId, ct));

    [HttpPost("quote")]
    public async Task<IActionResult> Quote(int parentId, QuoteRequest request, CancellationToken ct)
    {
        var quote = await calculator.QuoteAsync(parentId, request.Items, ct);
        return quote is null ? BadRequest(new { code = "invalid_selection" }) : Ok(quote);
    }

    [HttpPost("payments/cash")]
    public async Task<IActionResult> RecordCash(int parentId, RecordCashRequest request, CancellationToken ct)
    {
        if (request.RequestId == Guid.Empty) return BadRequest(new { code = "invalid_request" });

        // The admin's own id comes from signed in token
        if (!int.TryParse(User.FindFirst("sub")?.Value, out var adminId)) return Unauthorized();

        // The same request id (double tap, retry) give back the first result, so save nothing new
        var existing = await FindByRequestIdAsync(request.RequestId, ct);
        if (existing is not null) return SameRequest(existing, parentId);

        if (!await db.Parents.AnyAsync(p => p.Id == parentId && p.IsActive, ct)) return NotFound();

        // The server works out the amounts so the screen never send a price.
        var quote = await calculator.QuoteAsync(parentId, request.Items, ct);
        if (quote is null) return BadRequest(new { code = "invalid_selection" });
        if (quote.Fees.Count == 0 && quote.Registrations.Count == 0) return Conflict(new { code = "nothing_to_pay" });
        if (quote.Total != request.ExpectedTotal) return Conflict(new { code = "total_changed" });

        var session = new PaymentSession
        {
            ParentId = parentId,
            TotalAmount = quote.Total,
            Method = PaymentMethod.Cash,
            Status = PaymentStatus.Paid,
            Notes = request.Notes?.Trim(),
            RequestId = request.RequestId,
            Reference = PaymentReference.New(),
            PaidAt = DateTime.UtcNow,
            CreatedByUserId = adminId,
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
            // One save, the session and all its lines go in together or not at all
            await db.SaveChangesAsync(ct);
        } 
        catch (DbUpdateException ex)
        {
            var pg = ex.InnerException as PostgresException;

            if (pg is null || pg.SqlState != PostgresErrorCodes.UniqueViolation) throw;

            db.ChangeTracker.Clear();
            var savedPayment = await FindByRequestIdAsync(request.RequestId, ct);
            return savedPayment is not null ? SameRequest(savedPayment, parentId) : Conflict(new { code = "already_paid" });
        }

        return Ok(ToReceipt(session));
    }

    private Task<PaymentSession?> FindByRequestIdAsync(Guid requestId, CancellationToken ct) => db.PaymentSessions.AsNoTracking().FirstOrDefaultAsync(p => p.RequestId == requestId, ct);

    //  the request id must belong to a cash payment of same parent.
    private IActionResult SameRequest(PaymentSession existing, int parentId) => existing.ParentId == parentId && existing.Method == PaymentMethod.Cash ? Ok(ToReceipt(existing)) : Conflict(new { code = "request_id_reused" });

    private static PaymentReceipt ToReceipt(PaymentSession s) => new(s.Id, s.Reference, s.TotalAmount, s.PaidAt ?? s.CreatedAt);
}
