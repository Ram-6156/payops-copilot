using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using PayOps.Domain;

namespace PayOps.Infrastructure.Gateway;

public class GatewayOptions
{
    public string CallbackSecret { get; set; } = "";
    /// <summary>Share of payment callbacks the gateway never sends (transaction stays Pending).</summary>
    public double DroppedCallbackRate { get; set; } = 0.02;
    /// <summary>Share of payment callbacks the gateway sends twice.</summary>
    public double DuplicateCallbackRate { get; set; } = 0.05;
}

public record CallbackPayload(string Event, string Reference, string? ErrorCode)
{
    public const string Captured = "payment.captured";
    public const string Failed = "payment.failed";
    public string ToJson() => JsonSerializer.Serialize(this, JsonSerializerOptions.Web);
    public static CallbackPayload? Parse(string json)
    {
        try { return JsonSerializer.Deserialize<CallbackPayload>(json, JsonSerializerOptions.Web); }
        catch (JsonException) { return null; }
    }
}

/// <summary>Stands in for Razorpay / Stripe / Cashfree. Outcomes are random but realistic.</summary>
public partial class MockGateway(Random random)
{
    [GeneratedRegex("^[A-Z]{4}0[A-Z0-9]{6}$")]
    private static partial Regex IfscPattern();

    /// <summary>Null means success, otherwise the gateway error code.</summary>
    public string? DecidePaymentOutcome() => random.NextDouble() switch
    {
        < 0.025 => ErrorCodes.CardDeclined,
        < 0.045 => ErrorCodes.InsufficientFunds,
        < 0.055 => ErrorCodes.BadRequest,
        < 0.065 => ErrorCodes.GatewayTimeout,
        _ => null
    };

    public string? DecidePayoutOutcome(Merchant m) =>
        !IfscPattern().IsMatch(m.BeneficiaryIfsc) ? ErrorCodes.InvalidAccount
        : random.NextDouble() < 0.05 ? ErrorCodes.GatewayTimeout
        : null;

    public double Roll() => random.NextDouble();

    public string NewReference(Provider p)
    {
        var prefix = p switch { Provider.Razorpay => "pay_", Provider.Stripe => "pi_", _ => "cf_" };
        Span<byte> bytes = stackalloc byte[8];
        random.NextBytes(bytes);
        return prefix + Convert.ToHexStringLower(bytes);
    }
}

public static class CallbackSigner
{
    public static string Sign(string secret, string payload) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));

    public static bool Verify(string secret, string payload, string? signature) =>
        signature is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Sign(secret, payload)), Encoding.ASCII.GetBytes(signature.ToLowerInvariant()));
}
