using System.Text.Json;

namespace PayOps.Infrastructure.Gateway;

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
