using System.Globalization;
using api.Data;
using api.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace api.Controllers;

[ApiController]
[Route("api/payments/toyyibpay")]
[AllowAnonymous]
public class ToyyibPayCallbackController(AppDbContext db, ToyyibPayClient toyyibPay, IOptions<ToyyibPayOptions> options) : ControllerBase
{
    // No param on purpose cause otherwise .NET reads the body before can save it.
    [HttpPost("callback")]
    [EnableRateLimiting("callback")]
    [RequestSizeLimit(8192)]
    public async Task<IActionResult> Callback()
    {
        var ct = HttpContext.RequestAborted;

        // 1. Keep exactly what arrived before anything can go wrong.
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body, leaveOpen: true);
        var raw = await reader.ReadToEndAsync(ct);
        Request.Body.Position = 0;

        var log = new PaymentCallbackLog { RawBody = raw.Replace("\0", ""), Outcome = "received" };
        db.PaymentCallbackLogs.Add(log);
        await db.SaveChangesAsync(ct);

        if (!Request.HasFormContentType) return await Finish(log, "not_a_form");

        var form = await Request.ReadFormAsync(ct);
        var refNo = form["refno"].ToString();
        var status = form["status"].ToString();
        var orderId = form["order_id"].ToString();
        var billCode = form["billcode"].ToString();
        log.Reference = orderId;

        // 2. HASH
        log.HashValid = CallbackHash.IsValid(
            options.Value.SecretKey, status, orderId, refNo, form["hash"].ToString()
        );
        if (!log.HashValid) return await Finish(log, "bad_hash");

        // 3. Only success matters. After failed parent can pay again on the same bill.

        if (status != "1") return await Finish(log, "not_successful", $"status{status}: {form["reason"]}");

        // 4. System Record (Admin Record)
        var session = await db.PaymentSessions.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Reference == orderId, ct);
        if (session is null) return await Finish(log, "unknown_reference");
        log.SessionId = session.Id;

        if (session.Method != PaymentMethod.BankTransfer) return await Finish(log, "wrong_method");
        if (session.Status == PaymentStatus.Paid) return await Finish(log, "duplicate");
        if (session.Status != PaymentStatus.Pending) return await Finish(log, "late_payment", "Check by hand");
        if (billCode.Length == 0 || session.ProviderBillCode != billCode) return await Finish(log, "bill_mismatch");

        // 5. ASK TOYYIB PAY FOR THE TXN SO DONT EVER TRUST THE MESSAGE FROM BODY
        List<ToyyibPayTransaction> transactions;
        try
        {
            transactions = await toyyibPay.GetBillTransactionsAsync(billCode, ct);
        } 
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            
            return await Finish(log, "gateway_unavailable", ex.Message, StatusCodes.Status503ServiceUnavailable);
        }

        var successful = transactions
            .Where(t => t.BillpaymentStatus == "1" && t.BillExternalReferenceNo == session.Reference)
            .ToList();

        if (successful.Count == 0) return await Finish(log, "not_confirmed");

        var payment = successful.FirstOrDefault(t =>
            decimal.TryParse(t.BillpaymentAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) && amount == session.TotalAmount
        );

        if (payment is null) return await Finish(log, "amount_mismatch", $"Expected {session.TotalAmount}, got {successful[0].BillpaymentAmount}");

        // 6. MARK PAID ONCE ONLY
        var providerRef = string.IsNullOrEmpty(payment.BillpaymentInvoiceNo) ? refNo : payment.BillpaymentInvoiceNo;

        await using var transaction = await db.Database.BeginTransactionAsync();

        // WHERE STATUS == PENDING MEANS ONLY 1 of 2 SIMULTANEOUS CALLBACK CAN BE CALLED. IMPLEMENTING DB LOCK HERE
        var updated = await db.PaymentSessions
            .Where(p => p.Id == session.Id && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(set => set
                .SetProperty(p => p.Status, PaymentStatus.Paid)
                .SetProperty(p => p.PaidAt, DateTime.UtcNow)
                .SetProperty(p => p.ProviderTransactionRef, providerRef)
                .SetProperty(p => p.Channel, payment.BillpaymentChannel)
            );

        if (updated == 0)
        {
            await transaction.RollbackAsync();
            return await Finish(log, "duplicate");
        }

        // The email job is saved together with Paid so it will not lost.
        db.OutboxMessages.Add(new OutboxMessage { Type = "PaymentReceiptEmail", Payload = session.Id.ToString() });
        log.Outcome = "paid";
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok();
    }

    private async Task<IActionResult> Finish(
        PaymentCallbackLog log, string outcome, string? note = null, int statusCode = StatusCodes.Status200OK)
    {
        log.Outcome = outcome;
        log.Note = note;
        await db.SaveChangesAsync();
        return StatusCode(statusCode);
    }
}
