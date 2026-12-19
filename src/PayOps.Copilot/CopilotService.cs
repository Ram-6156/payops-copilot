using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using PayOps.Copilot.Rag;
using PayOps.Copilot.Tools;
using PayOps.Domain;
using PayOps.Infrastructure;

namespace PayOps.Copilot;

/// <summary>The "Copilot" config section, e.g. <c>Copilot__ChatModel=llama3.1:8b</c> to switch models.</summary>
public class CopilotOptions
{
    public string OllamaUrl { get; set; } = "http://localhost:11434";
    public string ChatModel { get; set; } = "qwen3:8b";
    public string EmbeddingModel { get; set; } = "nomic-embed-text";
    public string RunbooksPath { get; set; } = "docs/runbooks";
    public int TimeoutSeconds { get; set; } = 300;
}

public record ToolCallTrace(
    [property: Description("The tool the model chose, for example `MerchantOverview`.")] string Name,
    [property: Description("The arguments it passed, as JSON.")] string Arguments);

/// <summary>
/// What /api/copilot/ask returns: the answer, every tool the model called, the runbook files it was given,
/// any proposals it created (still waiting for approval), and the cost in tokens and time.
/// </summary>
public record CopilotAnswer(
[property: Description("The answer: root cause, evidence and recommended action.")] string Answer,
    [property: Description("Every tool the model called to look at the data, in order.")] List<ToolCallTrace> ToolCalls,
    [property: Description("The runbook files given to the model for this question.")] List<string> Sources,
    [property: Description("Actions it proposed. They wait in /api/copilot/proposals until someone approves them.")] List<Guid> ProposalIds,
    [property: Description("Tokens sent to the model.")] long InputTokens,
    [property: Description("Tokens the model generated.")] long OutputTokens,
    [property: Description("Total time to answer, in milliseconds.")] long LatencyMs,
    [property: Description("The model that answered, for example `qwen3:8b`.")] string Model);

/// <summary>
/// Answers one question: retrieves runbook sections, runs the agent with the tools, and logs the query
/// (tools, tokens, latency, error) to CopilotQueryLogs, even when it fails.
/// </summary>
public class CopilotService(
    IChatClient chat, OpsTools ops, RunbookTools runbooks, ActionTools actions,
    PayOpsDbContext db, CopilotOptions options, ILogger<CopilotService> logger)
{
    public const int MaxQuestionLength = 2000;

    public static string Instructions(DateTime nowUtc, IEnumerable<RunbookHit> runbookSections) => $"""
        You are PayOps Copilot, an assistant for engineers on call for a payment platform.
        The current time is {nowUtc:yyyy-MM-dd HH:mm} UTC.

        Rules:
        - Always call at least one tool before answering. Get every fact from the tools.
          Never invent ids, amounts, merchants, times or counts. Never add up amounts yourself: only quote a total that a tool returned. All amounts are in Indian rupees (₹).
        - Take the recommended action from the runbook sections below. Cite their file names exactly as written in [brackets].
          Never cite a runbook that is not listed.
        - Every tool result explains its error codes in a "Meaning" field: use it to explain the root cause.
        - You cannot change anything. If the question asks you to retry failed or timed-out payouts, call
          ProposeRetriesForFailedPayouts before you answer (ProposePayoutRetry is only for one specific payout id).
          Writing "propose a retry" in the answer does nothing: only the tool call creates a proposal. A person approves each one.
        - If the tools show nothing unusual, say so plainly.

        Answer in this format, briefly:
        Root cause: <one or two sentences>
        Evidence: <the numbers and times from the tools>
        Recommended action: <the steps from the runbook> (source: <runbook file name>)

        Runbook sections that may be relevant:
        {string.Join("\n\n", runbookSections.Select(h => $"[{h.Source}]\n{h.Content}"))}
        """;

    public async Task<Result<CopilotAnswer>> AskAsync(string? question, CancellationToken ct = default)
    {
        question = question?.Trim() ?? "";
        if (question.Length is < 3 or > MaxQuestionLength)
            return new ServiceError(400, $"Question must be 3 to {MaxQuestionLength} characters.");

        var log = new CopilotQueryLog { Question = question, ToolsCalled = "", Model = options.ChatModel, CreatedAt = DateTime.UtcNow };
        var sw = Stopwatch.StartNew();
        try
        {
            // Retrieve up front instead of trusting the model to search: a small model often skips the tool
            // and invents a runbook name (seen in the baseline eval). The tool stays available for follow-ups.
            var sections = await runbooks.SearchRunbooks(question);
            var agent = new ChatClientAgent(chat, new ChatClientAgentOptions
            {
                Name = "PayOpsCopilot",
                ChatOptions = new ChatOptions
                {
                    Instructions = Instructions(DateTime.UtcNow, sections),
                    Tools = ToolCatalog.For(ops, runbooks, actions),
                    Temperature = 0 // same question, same tool choices: makes eval runs comparable
                }
            });

            var response = await RunWithRetryAsync(agent, question, ct);
            var calls = response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>()
                .Select(c => new ToolCallTrace(c.Name, JsonSerializer.Serialize(c.Arguments))).ToList();

            var answer = new CopilotAnswer(response.Text, calls, runbooks.SourcesUsed, actions.ProposalsCreated,
                response.Usage?.InputTokenCount ?? 0, response.Usage?.OutputTokenCount ?? 0, sw.ElapsedMilliseconds, options.ChatModel);

            log.Answer = answer.Answer;
            log.ToolsCalled = Truncate(string.Join(",", calls.Select(c => c.Name)), 500);
            log.InputTokens = answer.InputTokens;
            log.OutputTokens = answer.OutputTokens;
            return answer;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.Error = ex.Message;
            logger.LogError(ex, "Copilot query failed");
            throw;
        }
        finally
        {
            log.LatencyMs = sw.ElapsedMilliseconds;
            db.CopilotQueryLogs.Add(log);
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }

    /// <summary>One retry on a 5xx from the model server (Ollama returns occasional 500s under load). Tools are read-only or de-duplicated, so a rerun is safe.</summary>
    private async Task<AgentResponse> RunWithRetryAsync(ChatClientAgent agent, string question, CancellationToken ct)
    {
        try { return await agent.RunAsync(question, cancellationToken: ct); }
        catch (HttpRequestException ex) when ((int?)ex.StatusCode >= 500)
        {
            logger.LogWarning(ex, "Model server returned {Status}, retrying once", ex.StatusCode);
            return await agent.RunAsync(question, cancellationToken: ct);
        }
    }

    private static string Truncate(string s, int max) => s.Length > max ? s[..max] : s;
}
