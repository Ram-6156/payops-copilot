namespace PayOps.Domain;

public class Merchant
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string BeneficiaryAccount { get; set; }
    public required string BeneficiaryIfsc { get; set; }
    /// <summary>Settlement balance available for payouts and refunds.</summary>
    public decimal Balance { get; set; }
}
