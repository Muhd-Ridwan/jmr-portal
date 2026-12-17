using System.Globalization;
using System.Text.RegularExpressions;

namespace api.Payments;

// Toyyib allows letters, numbers space and _ only
public static partial class BillText
{
    // Short heading, up to 30 char. Example: "JMR Quran Reading"
    public static string Title(Quote quote)
    {
        var services = quote.Fees.Select(f => f.ServiceName)
            .Concat(quote.Registrations.Select(r => r.ServiceName))
            .Distinct()
            .ToList();

        return Clean(services.Count == 1 ? $"JMR {services[0]}" : "JMR Fees", 30);
    }


    // Up to 100 char
    public static string Describe(string reference, Quote quote)
    {
        var parts = quote.Fees
            .GroupBy(f => f.ServiceName)
            .Select(g => $"{g.Key} {Months(g.Min(f => f.Month), g.Max(f => f.Month))}")
            .ToList();

        if (quote.Registrations.Count > 0) parts.Add("Registration");

        return Clean($"{reference} {string.Join(" plus ", parts)}", 100);
    }

    private static string Clean(string text, int max)
    {
        var clean = NotAllowed().Replace(text, " ");
        return clean.Length <= max ? clean : clean[..max];
    }

    private static string Months(DateOnly first, DateOnly last) => first == last ? Name(first) : $"{Name(first)} to {Name(last)}";

    private static string Name(DateOnly month) => month.ToString("MMM yyyy", CultureInfo.InvariantCulture);

    [GeneratedRegex("[^A-Za-z0-9_ ]")]
    private static partial Regex NotAllowed();
}
