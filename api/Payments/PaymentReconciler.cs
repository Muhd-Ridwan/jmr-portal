using api.Data;
using Microsoft.EntityFrameworkCore;

namespace api.Payments;

// Finds online payments that are still Pending after their bill ran out, and settles them:
// Paid (if ToyyibPay says so) or Expired (the months are released again).
public class PaymentReconciler(AppDbContext db, PaymentConfirmer confirmer, ILogger<PaymentReconciler> logger)
{
    // Wait a little after the bill expires, in case the parent paid in the last minute.
    private static readonly TimeSpan Grace = TimeSpan.FromMinutes(5);

    // Older than this is left alone, so one stuck payment cannot block the others or fill the log forever.
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromDays(3);

    private const int BatchSize = 20;

    public async Task RunOnceAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        var stuck = await db.PaymentSessions.AsNoTracking()
            .Where(s => s.Status == PaymentStatus.Pending
                        && s.Method == PaymentMethod.BankTransfer
                        && s.ExpiresAt < now - Grace
                        && s.ExpiresAt > now - GiveUpAfter)
            .OrderBy(s => s.ExpiresAt)
            .Take(BatchSize)
            .ToListAsync(ct);

        foreach (var session in stuck)
        {
            if (ct.IsCancellationRequested) return;

            try
            {
                await ReconcileAsync(session, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                // One bad payment must not stop the others. Forget anything half-done.
                logger.LogError(ex, "Reconciling {Reference} failed", session.Reference);
                db.ChangeTracker.Clear();
            }
        }
    }

    private async Task ReconcileAsync(PaymentSession session, CancellationToken ct)
    {
        // No bill code means no bill was ever made, so nothing can have been paid.
        if (session.ProviderBillCode is not null)
        {
            var result = await confirmer.ConfirmAsync(session, null, null, ct);

            switch (result.Outcome)
            {
                case "paid":
                    logger.LogInformation("Reconciled {Reference}: it was paid", session.Reference);
                    return;

                case "duplicate":
                    return; // a callback or a check got there first

                case "not_confirmed":
                    break; // the bill ran out unpaid, so expire it below

                case "amount_mismatch":
                    // Money may have been taken for a different amount. Never expire this one.
                    logger.LogError("Reconciling {Reference}: {Note}. Check by hand.", session.Reference, result.Note);
                    return;

                default: // gateway_unavailable and anything unexpected
                    logger.LogWarning("Reconciling {Reference}: {Outcome} {Note}", session.Reference, result.Outcome, result.Note);
                    return;
            }
        }

        await ExpireAsync(session, ct);
    }

    private async Task ExpireAsync(PaymentSession session, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Only a payment that is still Pending. If a callback marked it Paid a moment ago, this finds nothing.
        var expired = await db.PaymentSessions
            .Where(s => s.Id == session.Id && s.Status == PaymentStatus.Pending)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.Status, PaymentStatus.Expired), ct);

        if (expired == 0)
        {
            await transaction.RollbackAsync(ct);
            return;
        }

        // Release the months so the parent can pay for them again.
        await db.FeePayments
            .Where(f => f.SessionId == session.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(f => f.IsVoided, true), ct);
        await db.RegistrationPayments
            .Where(r => r.SessionId == session.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(r => r.IsVoided, true), ct);

        await transaction.CommitAsync(ct);
        logger.LogInformation("Expired {Reference}: the bill ran out unpaid", session.Reference);
    }
}