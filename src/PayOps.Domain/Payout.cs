namespace PayOps.Domain;

/// <summary>Money sent from a merchant's balance to their bank account. <see cref="Attempts"/> counts gateway calls, including retries.</summary>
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
