namespace api.Payments;

public static class PaymentReference
{
    // Unique, hard to guess easy to read out loud.
    public static string New() => "JMR-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
}
