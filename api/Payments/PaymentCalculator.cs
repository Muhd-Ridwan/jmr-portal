using api.Data;
using Microsoft.EntityFrameworkCore;

namespace api.Payments;

public class PaymentCalculator(AppDbContext db)
{
    public const int MaxMonthsAhead = 12;

    private record Row(int ChildServiceId, string ChildName, string ServiceName, decimal Fee, decimal RegistrationFee, DateOnly FirstChargeMonth);

    // Current month in Malaysia Time
    public static DateOnly CurrentMonth()
    {
        var now = DateTime.UtcNow.AddHours(8);
        return new DateOnly(now.Year, now.Month, 1);
    }

    // The list where admin can tick it.
    public async Task<List<PayableService>> GetPayableAsync(int parentId, CancellationToken ct)
    {
        var (rows, taken, registered) = await LoadAsync(parentId, ct);
        var current = CurrentMonth();

        return rows.Select(r => new PayableService(
            r.ChildServiceId, r.ChildName, r.ServiceName, r.Fee, MonthsBetween(r.FirstChargeMonth, current).Count(m => !taken.Contains((r.ChildServiceId, m))),
            registered.Contains(r.ChildServiceId) ? 0 : r.RegistrationFee
        )).ToList();
    }

    // The bill for a choice. Return nul when the request is not valid
    // Unknown service, month more than 12
    public async Task<Quote?> QuoteAsync(int parentId, List<QuoteItem> items, CancellationToken ct)
    {
        // Each service can only appear once in a request.
        if (items.Select(i => i.ChildServiceId).Distinct().Count() != items.Count) return null;

        var current = CurrentMonth();
        var (rows, taken, registered) = await LoadAsync(parentId, ct);

        var fees = new List<QuoteFee>();
        var registration = new List<QuoteRegistration>();

        foreach (var item in items)
        {
            // Never more than 12 months
            var until = new DateOnly(item.UntilMonth.Year, item.UntilMonth.Month, 1);
            if (until > current.AddMonths(MaxMonthsAhead)) return null;

            // Must belong to the parent's active children. Anything else will be refused.
            var r = rows.FirstOrDefault(x => x.ChildServiceId == item.ChildServiceId);
            if (r is null) return null;

            // Every unpaid month from the first one through the chosen month so there will be no gaps.
            foreach (var month in MonthsBetween(r.FirstChargeMonth, until))
            {
                if (taken.Contains((r.ChildServiceId, month))) continue;
                fees.Add(new QuoteFee(r.ChildServiceId, r.ChildName, r.ServiceName, month, r.Fee));
            }

            if (!registered.Contains(r.ChildServiceId))
                registration.Add(new QuoteRegistration(r.ChildServiceId, r.ChildName, r.ServiceName, r.RegistrationFee));
        }

        var total = fees.Sum(f => f.Amount) + registration.Sum(x => x.Amount);
        return new Quote(fees, registration, total);
    }

    private async Task<(List<Row> Rows, HashSet<(int, DateOnly)> Taken, HashSet<int> Registered)> LoadAsync(
        int parentId, CancellationToken ct
    )
    {
        // The price is the service monthly fee unless the child has the override fees.
        var rows = await db.Children
             .Where(c => c.ParentId == parentId && c.IsActive)
             .SelectMany(
                 c => c.Services,
                 (c, s) => new Row(
                     s.Id, c.Name, s.ServiceType.Name,
                     s.MonthlyFeeOverride ?? s.ServiceType.MonthlyFee,
                     s.ServiceType.RegistrationFee, s.FirstChargeMonth))
            .ToListAsync(ct);

        rows = rows.OrderBy(r => r.ChildName).ThenBy(r => r.ServiceName).ToList();

        var ids = rows.Select(r => r.ChildServiceId).ToList();

        // Taken means any line that is not voided: paid, waiting for the gateway or review.
        var taken = (await db.FeePayments
                .Where(f => ids.Contains(f.ChildServiceId) && !f.IsVoided)
                .Select(f => new { f.ChildServiceId, f.Month })
                .ToListAsync(ct))
            .Select(f => (f.ChildServiceId, f.Month))
            .ToHashSet();

        var registered = (await db.RegistrationPayments
                .Where(r => ids.Contains(r.ChildServiceId) && !r.IsVoided)
                .Select(r => r.ChildServiceId)
                .ToListAsync(ct))
            .ToHashSet();

        return (rows, taken, registered);
    }

    private static IEnumerable<DateOnly> MonthsBetween(DateOnly first, DateOnly last)
    {
        // FOR SAFETY SO THERE WILL BE NO MORE PREVIOUS 10 YEARS.
        var earliest = last.AddYears(-10);
        for (var month = first < earliest ? earliest : first; month <= last; month = month.AddMonths(1))
        {
            yield return month;
        }
    }
}