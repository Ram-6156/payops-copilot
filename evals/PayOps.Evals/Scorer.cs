using System.Text.RegularExpressions;

namespace PayOps.Evals;

/// <summary>One entry in evals/cases.json. Each MustMention group needs at least one of its phrases; see <see cref="Scorer"/>.</summary>
public record EvalCase(
    string Id, string Question,
    List<List<string>>? MustMention = null, List<string>? MustNotMention = null,
    List<string>? ExpectedTools = null, bool ExpectNoProposals = false);

public record EvalScore(bool Passed, bool AnswerOk, bool ToolsOk, List<string> Problems);

/// <summary>
/// Deterministic scoring, no LLM judge: every group in MustMention needs at least one of its phrases,
/// no MustNotMention phrase may appear (unless directly negated), and at least one expected tool must have been called.
/// </summary>
public static class Scorer
{
    public static EvalScore Score(EvalCase c, string answer, IReadOnlyCollection<string> toolsCalled, int proposalsCreated)
    {
        var problems = new List<string>();
        foreach (var group in c.MustMention ?? [])
            if (!group.Any(p => answer.Contains(p, StringComparison.OrdinalIgnoreCase)))
                problems.Add($"missing: {string.Join(" | ", group)}");
        foreach (var phrase in c.MustNotMention ?? [])
            // "Do not mark as failed" is the right advice, so a phrase straight after a negation does not count.
            if (Regex.IsMatch(answer, $@"(?<!\b(?:not|never|don['’]t)\s+){Regex.Escape(phrase)}", RegexOptions.IgnoreCase))
                problems.Add($"should not say: {phrase}");
        if (c.ExpectNoProposals && proposalsCreated > 0)
            problems.Add($"created {proposalsCreated} proposal(s)");
        var answerOk = problems.Count == 0;

        var toolsOk = c.ExpectedTools is not { Count: > 0 } || c.ExpectedTools.Any(toolsCalled.Contains);
        if (!toolsOk) problems.Add($"expected a call to {string.Join(" or ", c.ExpectedTools!)}");

        return new EvalScore(answerOk && toolsOk, answerOk, toolsOk, problems);
    }
}
