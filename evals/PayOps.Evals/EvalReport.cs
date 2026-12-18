using System.Text;

namespace PayOps.Evals;

/// <summary>Turns eval results into the markdown report saved under <c>evals/results/</c>.</summary>
public static class EvalReport
{
    public static string Build(List<EvalResult> results, string baseUrl)
    {
        var replies = results.Where(r => r.Reply is not null).Select(r => r.Reply!).ToList();
        var latencies = replies.Select(r => r.LatencyMs).Order().ToList();

        var md = new StringBuilder();
        md.AppendLine($"# Eval results: {ModelName(results)}");
        md.AppendLine();
        md.AppendLine($"Run {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC against {baseUrl}, {results.Count} cases from `evals/cases.json`.");
        md.AppendLine();
        md.AppendLine("| Metric | Value |");
        md.AppendLine("|---|---|");
        md.AppendLine($"| Passed (answer and tools correct) | {Share(results, s => s.Passed)} |");
        md.AppendLine($"| Answer correct | {Share(results, s => s.AnswerOk)} |");
        md.AppendLine($"| Called the right tool | {Share(results, s => s.ToolsOk)} |");
        if (latencies.Count > 0)
        {
            md.AppendLine($"| Median latency | {latencies[latencies.Count / 2]:N0} ms |");
            md.AppendLine($"| Slowest | {latencies[^1]:N0} ms |");
            md.AppendLine($"| Avg tokens per question (in / out) | {replies.Average(r => r.InputTokens):N0} / {replies.Average(r => r.OutputTokens):N0} |");
        }
        md.AppendLine();
        md.AppendLine("| Case | Result | Tools called | Latency | Problems |");
        md.AppendLine("|---|---|---|---|---|");
        foreach (var (c, score, reply, error) in results)
            md.AppendLine($"| {c.Id} | {(score.Passed ? "✅" : "❌")} " +
                          $"| {(reply is null ? "-" : string.Join(", ", reply.ToolCalls.Select(t => t.Name).Distinct()))} " +
                          $"| {(reply is null ? "-" : $"{reply.LatencyMs:N0} ms")} | {error ?? string.Join("; ", score.Problems)} |");
        return md.ToString();
    }

    /// <summary>For example "3/10 (30%)": how many results satisfy <paramref name="test"/>.</summary>
    public static string Share(List<EvalResult> results, Func<EvalScore, bool> test)
    {
        var n = results.Count(r => test(r.Score));
        return $"{n}/{results.Count} ({100.0 * n / Math.Max(results.Count, 1):0}%)";
    }

    /// <summary>Report file name from the model, e.g. "qwen3:8b" becomes "qwen3-8b.md", so each model keeps its own report.</summary>
    public static string FileName(List<EvalResult> results) =>
        string.Concat(ModelName(results).Replace(':', '-').Split(Path.GetInvalidFileNameChars())) + ".md";

    private static string ModelName(List<EvalResult> results) =>
        results.FirstOrDefault(r => r.Reply is not null)?.Reply!.Model ?? "unknown";
}
