using System.Globalization;
using api.Data;
using Microsoft.EntityFrameworkCore;

namespace api.Payments;

// Outcome uses the same words as PaymentCallbackLog.Outcome.
public record ConfirmResult(string Outcome, string? Note = null);

// Asks ToyyibPay what really happened to a bill, and only if it was paid, marks our payment Paid.
// Used by the callback, by the "check now" call of the result page, and later by the reconciliation job.
public class PaymentConfirmer(AppDbContext db, ToyyibPayClient toyyibPay)
{
    // session: the payment as loaded from the database.
    // fallbackRef: the gateway's own reference when the caller has one (the callback does).
    // log: when given, it is marked "paid" in the same save, so the log and the payment can never disagree.
    public async Task<ConfirmResult> ConfirmAsync(
        PaymentSession session, string? fallbackRef, PaymentCallbackLog? log, CancellationToken ct
    )
    {
        if (string.IsNullOrEmpty(session.ProviderBillCode)) return new("no_bill");

        // ASK TOYYIBPAY FOR THE TRANSACTIONS. NEVER TRUST A MESSAGE FROM THE BROWSER OR A CALLBACK BODY.
        List<ToyyibPayTransaction> transactions;
        try
        {
            transactions = await toyyibPay.GetBillTransactionsAsync(session.ProviderBillCode, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return new("gateway_unavailable", ex.Message);
        }

        var successful = transactions
            .Where(t => t.BillpaymentStatus == "1" && t.BillExternalReferenceNo == session.Reference)
            .ToList();

        if (successful.Count == 0) return new("not_confirmed");

        var payment = successful.FirstOrDefault(t => decimal.TryParse(t.BillpaymentAmount, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) && amount == session.TotalAmount);

        if (payment is null)
            return new("amount_mismatch", $"Expected {session.TotalAmount}, got {successful[0].BillpaymentAmount}");

        // MARK PAID ONCE ONLY
        var providerRef = string.IsNullOrEmpty(payment.BillpaymentInvoiceNo) ? fallbackRef : payment.BillpaymentInvoiceNo;

        await using var transaction = await db.Database.BeginTransactionAsync();

        // WHERE STATUS == PENDING MEANS ONLY ONE OF 2 SIMULTANEOUS CALLES BEING CALLED.
        var updated = await db.PaymentSessions
            .Where(p => p.Id == session.Id && p.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(set => set
                    .SetProperty(p => p.Status, PaymentStatus.Paid)
                    .SetProperty(p => p.PaidAt, DateTime.UtcNow)
                    .SetProperty(p => p.ProviderTransactionRef, providerRef)
                    .SetProperty(p => p.Channel, payment.BillpaymentChannel));

        if (updated == 0)
        {
            await transaction.RollbackAsync();
            return new("duplicate");
        }

        // THE EAMIL JOB IS SAVED TOGETHER WITH PAID SO IT WILL NOT BE LOST.
        db.OutboxMessages.Add(new OutboxMessage { Type = "PaymentReceiptEmail", Payload = session.Id.ToString() });
        if (log is not null) log.Outcome = "paid";
        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        return new("paid");
    }
}
