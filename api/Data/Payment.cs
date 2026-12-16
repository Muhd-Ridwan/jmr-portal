namespace api.Data;

public enum PaymentMethod { Cash, BankTransfer, Qr }

// Pending -> Paid | Failed | Expired. Paid is final and will never changes afterwards.
public enum PaymentStatus { Pending, AwaitingReview, Paid, Failed, Expired }

// One visit or one online bill. All the fee lines of that payment belong to it.
public class PaymentSession
{
    public int Id { get; set; }
    public int ParentId { get; set; }
    public Parent Parent { get; set; } = null!;

    // Calculated by the server, never taken from browser. Stored in RM.
    // Conver to cents only at the gateway boundary
    public decimal TotalAmount { get; set; }
    public PaymentMethod Method { get; set; }
    public PaymentStatus Status { get; set; }
    public string? Notes { get; set; }

    // For what parent sees in history.
    public string? Channel {  get; set; }

    // FOR QR ONLY
    public string? ReceiptFile { get; set; }
    public int? ReviewedByUserId { get; set; }
    public AppUser? ReviewedBy {  get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }

    // Idempotency: The screen makes one random id per "Pay" attempt and resend the same one on retry.
    public Guid RequestId { get; set; }

    // Own unique reference, sent to the gateway as billExternalReferenceNo.
    public string Reference { get; set; } = string.Empty;

    // Online Payment only. Filled in when the gateway answers
    public string? ProviderBillCode { get; set; }
    public string? ProviderTransactionRef { get; set; }
    public DateTime? ExpiresAt { get; set; }
    
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public int CreatedByUserId { get; set; }
    public AppUser CreatedBy { get; set; } = null!;
    public List<FeePayment> Fees { get; set; } = [];
    public List<RegistrationPayment> Registrations { get; set; } = [];
}

// One Service of on child, for one month. Month is always the 1st month.
public class FeePayment
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    // "= null!" does NOT mean it is null. It means: "it will never be null when used,
    // EF fills it in. Compiler, don't warn." Use .Include() when you need it.
    public PaymentSession Session { get; set; } = null!;
    public int ChildServiceId { get; set; }
    public ChildService ChildService { get; set; } = null!;
    public DateOnly Month {  get; set; }
    public decimal Amount { get; set; } // the price at the time of payment
    public bool IsVoided { get; set; } // True when session failed or expired
}

// One time fee for one service of one child.
public class RegistrationPayment
{
    public int Id { get; set; }
    public int SessionId { get; set; }
    public PaymentSession Session { get; set; } = null!;
    public int ChildServiceId { get; set; }
    public ChildService ChildService { get; set; } = null!;
    public decimal Amount { get; set; }
    public bool IsVoided { get; set; }
}

// Every callback that reaches backend, exactly as received even the bad ones.
public class PaymentCallbackLog
{
    public long Id { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public string RawBody { get; set; } = string.Empty;
    public string? Reference { get; set; }
    public int? SessionId { get; set; }
    public bool HashValid { get; set; }
    // FOR EXAMPLE: PAID, DUPLICATE, FAILED, BAD_HASH, AMOUNT_MISMATCH, UNKNOWN REFERENCE
    public string Outcome { get; set; } = string.Empty;
    public string? Note { get; set; }
}

public enum OutboxStatus { Pending, Done, Dead }

public class OutboxMessage
{
    public long Id { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Payload {  get; set; } = string.Empty;
    public OutboxStatus Status { get; set; } = OutboxStatus.Pending;
    public int Attempts { get; set; }
    public DateTime NextAttemptAt {  get; set; } = DateTime.UtcNow;
    public string? LastError { get; set; }
    public DateTime CreatedAt {  get; set; } = DateTime.UtcNow;
    public DateTime? ProcessedAt { get; set; }
}