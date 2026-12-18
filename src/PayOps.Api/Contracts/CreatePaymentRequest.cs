using PayOps.Domain;

namespace PayOps.Api.Contracts;

public record CreatePaymentRequest(int MerchantId, decimal Amount, Provider Provider);
