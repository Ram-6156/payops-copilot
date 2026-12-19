namespace PayOps.Infrastructure.Payments;

/// <summary>Input checks shared by the payment, payout and refund services.</summary>
internal static class Guard
{
    public static readonly ServiceError KeyReused = new(409, "Idempotency-Key was already used with a different request.");

    /// <summary>The first problem with the amount or the Idempotency-Key, or null when both are valid.</summary>
    public static ServiceError? Check(decimal amount, string? idempotencyKey) =>
        amount <= 0 || amount > 1_000_000 ? new(400, "Amount must be between 0 and 1,000,000.")
        : decimal.Round(amount, 2) != amount ? new(400, "Amount can have at most 2 decimal places.")
        : string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 64
            ? new(400, "Idempotency-Key header is required (max 64 chars).")
        : null;
}
