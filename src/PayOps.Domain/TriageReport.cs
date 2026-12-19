using System.ComponentModel;

namespace PayOps.Domain;

/// <summary>Output of the scheduled triage job.</summary>
public class TriageReport
{
    public long Id { get; set; }
    public DateTime WindowStart { get; set; }
    public DateTime WindowEnd { get; set; }
    public int FindingCount { get; set; }
    [Description("The problems found, as a JSON array of strings (one sentence each).")]
    public required string Findings { get; set; }
    [Description("The model's short written summary of the findings.")]
    public required string Summary { get; set; }
    public DateTime CreatedAt { get; set; }
}
