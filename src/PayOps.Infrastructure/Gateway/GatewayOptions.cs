namespace PayOps.Infrastructure.Gateway;

/// <summary>The "Gateway" config section. The API refuses to start without <see cref="CallbackSecret"/>.</summary>
public class GatewayOptions
{
    public string CallbackSecret { get; set; } = "";
    /// <summary>Share of payment callbacks the gateway never sends (transaction stays Pending).</summary>
    public double DroppedCallbackRate { get; set; } = 0.02;
    /// <summary>Share of payment callbacks the gateway sends twice.</summary>
    public double DuplicateCallbackRate { get; set; } = 0.05;
}
