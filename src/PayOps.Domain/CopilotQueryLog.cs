namespace PayOps.Domain;

/// <summary>One question to the copilot: what it used, what it cost, how long it took.</summary>
public class CopilotQueryLog
{
    public long Id { get; set; }
    public required string Question { get; set; }
    public string? Answer { get; set; }
    public string? Error { get; set; }
    public required string ToolsCalled { get; set; }
    public long InputTokens { get; set; }
    public long OutputTokens { get; set; }
    public long LatencyMs { get; set; }
    public required string Model { get; set; }
    public DateTime CreatedAt { get; set; }
}
