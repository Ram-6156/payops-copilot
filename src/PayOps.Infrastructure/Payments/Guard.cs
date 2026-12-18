namespace PayOps.Infrastructure.Payments;

/// <summary>Input checks shared by the payment, payout and refund services.</summary>
internal static class Guard
{
    public static void Amount(decimal amount)
    {
        if (amount <= 0 || amount > 1_000_000) throw new AppException(400, "Amount must be between 0 and 1,000,000.");
        if (decimal.Round(amount, 2) != amount) throw new AppException(400, "Amount can have at most 2 decimal places.");
    }

    public static void IdempotencyKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 64) throw new AppException(400, "Idempotency-Key header is required (max 64 chars).");
    }
}
