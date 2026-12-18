namespace PayOps.Domain;

/// <summary>Output of the scheduled triage job.</summary>
public class TriageReport
{
    public long Id { get; set; }
    public DateTime WindowStart { get; set; }
    public DateTime WindowEnd { get; set; }
    public int FindingCount { get; set; }
    public required string Findings { get; set; }
    public required string Summary { get; set; }
    public DateTime CreatedAt { get; set; }
}
