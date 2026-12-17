namespace PayOps.Domain;

public enum Provider { Razorpay, Stripe, Cashfree }
public enum TransactionStatus { Pending, Succeeded, Failed }
public enum PayoutStatus { Queued, Processing, Processed, Failed }
public enum RefundStatus { Processed, Failed }

public static class ErrorCodes
{
    public const string GatewayTimeout = "GATEWAY_TIMEOUT";
    public const string BadRequest = "BAD_REQUEST_ERROR";
    public const string CardDeclined = "CARD_DECLINED";
    public const string InsufficientFunds = "INSUFFICIENT_FUNDS";       // customer side
    public const string InvalidAccount = "INVALID_ACCOUNT";             // beneficiary bank details
    public const string InsufficientBalance = "INSUFFICIENT_BALANCE";   // merchant settlement balance

    public static bool IsRetryable(string? code) => code == GatewayTimeout;
}

public class Merchant
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string BeneficiaryAccount { get; set; }
    public required string BeneficiaryIfsc { get; set; }
    /// <summary>Settlement balance available for payouts and refunds.</summary>
    public decimal Balance { get; set; }
}

/// <summary>A pay-in: a customer paying a merchant through a gateway.</summary>
public class Transaction
{
    public Guid Id { get; set; }
    public int MerchantId { get; set; }
    public Merchant? Merchant { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "INR";
    public Provider Provider { get; set; }
    public TransactionStatus Status { get; set; }
    public string? ErrorCode { get; set; }
    public required string GatewayReference { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Payout
{
    public Guid Id { get; set; }
    public int MerchantId { get; set; }
    public Merchant? Merchant { get; set; }
    public decimal Amount { get; set; }
    public PayoutStatus Status { get; set; }
    public string? ErrorCode { get; set; }
    public int Attempts { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class Refund
{
    public Guid Id { get; set; }
    public Guid TransactionId { get; set; }
    public Transaction? Transaction { get; set; }
    public decimal Amount { get; set; }
    public RefundStatus Status { get; set; }
    public string? ErrorCode { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>Every webhook received, valid or not: the audit trail incidents are debugged from.</summary>
public class CallbackLog
{
    public long Id { get; set; }
    public Provider Provider { get; set; }
    public required string EventType { get; set; }
    public required string ReferenceId { get; set; }
    public required string Payload { get; set; }
    public bool SignatureValid { get; set; }
    public bool IsDuplicate { get; set; }
    public DateTime ReceivedAt { get; set; }
}
