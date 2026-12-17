using System.ComponentModel.DataAnnotations;

namespace api.Payments;

// What screen will sends for which service to pay and until which month for each one.
// UntilMonth: Any day in the month is fine, the server uses month.
public record QuoteItem(int ChildServiceId, DateOnly UntilMonth);

public record QuoteRequest(
    [Required, MinLength(1), MaxLength(50)] List<QuoteItem> Items
);

// One row per service of each active child. For admin screen to shows and can tick.
public record PayableService(
    int ChildServiceId, string ChildName, string ServiceName, decimal MonthlyFee, int OwedMonths, decimal RegistrationOwed
);

// What the server will sends back which is the bill before anything is paid.
public record QuoteFee(int ChildServiceId, string ChildName, string ServiceName, DateOnly Month, decimal Amount);
public record QuoteRegistration(int ChildServiceId, string ChildName, string ServiceName, decimal Amount);
public record Quote(List<QuoteFee> Fees, List<QuoteRegistration> Registrations, decimal Total);

// What screen send to record a cash payment. Request id made once when the screen opens.
public record RecordCashRequest(
    Guid RequestId,
    [Required, MinLength(1), MaxLength(50)] List<QuoteItem> Items,
    decimal ExpectedTotal,
    [MaxLength(500)] string? Notes
);

// The short answer after saving.
public record PaymentReceipt(int Id, string Reference, decimal Total, DateTime PaidAt);

public record StartOnlinePaymentRequest(
    Guid RequestId,
    [Required, MinLength(1), MaxLength(50)] List<QuoteItem> Items,
    decimal ExpectedTotal
);

public record OnlinePaymentStarted(string Reference, decimal Total, string PaymentUrl);

// Month is empty for a registration fee.
public record MyPaymentLine(string ChildName, string ServiceName, DateOnly? Month, decimal Amount);

// Payment URL is only filled in while the parent can still pay on the bill.
public record MyPayment(
    string Reference, string Status, string Method, decimal Total, DateTime CreatedAt, DateTime? PaidAt, DateTime? ExpiresAt, string? PaymentUrl, List<MyPaymentLine> Lines);