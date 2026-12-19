using System.ComponentModel;

namespace PayOps.Domain;

/// <summary>Money sent from a merchant's balance to their bank account. <see cref="Attempts"/> counts gateway calls, including retries.</summary>
public class Payout
{
    public Guid Id { get; set; }
    public int MerchantId { get; set; }
    public Merchant? Merchant { get; set; }
    public decimal Amount { get; set; }
    public PayoutStatus Status { get; set; }
    [Description("Why the payout failed, for example `INVALID_ACCOUNT` or `GATEWAY_TIMEOUT`. Empty unless `Failed`.")]
    public string? ErrorCode { get; set; }
    [Description("How many times the gateway was called, including automatic retries (at most 3).")]
    public int Attempts { get; set; }
    public required string IdempotencyKey { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
