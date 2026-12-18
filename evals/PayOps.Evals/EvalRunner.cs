using System.Net.Http.Json;
using System.Text.Json;

namespace PayOps.Evals;

/// <summary>The parts of the API's <c>/api/copilot/ask</c> response the evals read.</summary>
public record CopilotReply(string Answer, List<ToolCall> ToolCalls, List<Guid> ProposalIds,
    long InputTokens, long OutputTokens, long LatencyMs, string Model);

public record ToolCall(string Name);

/// <summary>One case after it ran. <see cref="Reply"/> is null when the request failed, and <see cref="Error"/> says why.</summary>
public record EvalResult(EvalCase Case, EvalScore Score, CopilotReply? Reply, string? Error);

/// <summary>Asks the running API each case's question and scores the answer, printing one line per case.</summary>
public class EvalRunner(HttpClient http)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<List<EvalResult>> RunAsync(IEnumerable<EvalCase> cases)
    {
        var results = new List<EvalResult>();
        foreach (var c in cases)
        {
            Console.Write($"{c.Id,-22} ");
            var result = await RunOneAsync(c);
            results.Add(result);
            Console.WriteLine(result.Reply is null
                ? $"ERROR {result.Error}"
                : $"{(result.Score.Passed ? "PASS" : "FAIL")} {result.Reply.LatencyMs,7} ms  {string.Join("; ", result.Score.Problems)}");
        }
        return results;
    }

    private async Task<EvalResult> RunOneAsync(EvalCase c)
    {
        try
        {
            var response = await http.PostAsJsonAsync("/api/copilot/ask", new { question = c.Question }, Json);
            response.EnsureSuccessStatusCode();
            var reply = (await response.Content.ReadFromJsonAsync<CopilotReply>(Json))!;
            var score = Scorer.Score(c, reply.Answer, reply.ToolCalls.Select(t => t.Name).ToList(), reply.ProposalIds.Count);
            return new EvalResult(c, score, reply, null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // A failed request counts as a failed case, so the run still finishes and reports it.
            return new EvalResult(c, new EvalScore(false, false, false, ["request failed"]), null, ex.Message);
        }
    }
}
