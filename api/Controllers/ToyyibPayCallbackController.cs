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
public class ToyyibPayCallbackController(AppDbContext db, PaymentConfirmer confirmer, IOptions<ToyyibPayOptions> options) : ControllerBase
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

        // 5. Ask ToyyibPay what really happened and mark Paid once only (shared with the "check now" call).
        var result = await confirmer.ConfirmAsync(session, refNo, log, ct);

        var statusCode = result.Outcome == "gateway_unavailable"
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status200OK;
        return await Finish(log, result.Outcome, result.Note, statusCode);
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
