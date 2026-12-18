namespace PayOps.Domain;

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
