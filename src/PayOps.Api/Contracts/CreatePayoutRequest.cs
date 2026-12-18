namespace PayOps.Api.Contracts;

public record CreatePayoutRequest(int MerchantId, decimal Amount);
