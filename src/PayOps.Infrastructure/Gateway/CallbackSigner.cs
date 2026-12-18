using System.Security.Cryptography;
using System.Text;

namespace PayOps.Infrastructure.Gateway;

/// <summary>Webhook signatures: hex HMAC-SHA256 of the raw body, compared in constant time so timing leaks nothing.</summary>
public static class CallbackSigner
{
    public static string Sign(string secret, string payload) =>
        Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload)));

    public static bool Verify(string secret, string payload, string? signature) =>
        signature is not null && CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Sign(secret, payload)), Encoding.ASCII.GetBytes(signature.ToLowerInvariant()));
}
