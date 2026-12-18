using PayOps.Domain;

namespace PayOps.Api.Contracts;

/// <summary>Filters for GET /api/payments, bound from the query string.</summary>
public record PaymentQuery(
    TransactionStatus? Status,
    Provider? Provider,
    int? MerchantId,
    DateTime? From,
    DateTime? To,
    int Take = 50);
