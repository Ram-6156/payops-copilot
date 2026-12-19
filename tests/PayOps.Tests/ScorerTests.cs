using PayOps.Evals;

namespace PayOps.Tests;

public class ScorerTests
{
    private static readonly EvalCase Case = new("c", "q",
        MustMention: [["razorpay"], ["timeout", "GATEWAY_TIMEOUT"]], MustNotMention: ["mark as failed"],
        ExpectedTools: ["FailureHotspots"], ExpectNoProposals: true);

    [Fact]
    public void Passes_when_every_group_is_mentioned_and_the_tool_was_called() =>
        Assert.True(Scorer.Score(Case, "Razorpay had a GATEWAY_TIMEOUT spike", ["FailureHotspots"], 0).Passed);

    [Theory]
    [InlineData("Razorpay timeout. Do not mark as failed.")]
    [InlineData("Razorpay timeout. Never mark as failed.")]
    public void Warning_against_the_forbidden_advice_is_not_a_mistake(string answer) =>
        Assert.True(Scorer.Score(Case, answer, ["FailureHotspots"], 0).Passed);

    [Theory]
    [InlineData("Razorpay was slow", "FailureHotspots", 0)]                  // missing the timeout group
    [InlineData("Razorpay timeout spike", "GetPayment", 0)]                 // wrong tool
    [InlineData("Razorpay timeout: mark as failed", "FailureHotspots", 0)]  // forbidden advice
    [InlineData("Razorpay timeout: do not wait, mark as failed", "FailureHotspots", 0)]  // the "not" belongs to something else
    [InlineData("Razorpay timeout: do not mark as failed yet. Later, mark as failed", "FailureHotspots", 0)]
    [InlineData("Razorpay timeout spike", "FailureHotspots", 1)]            // proposed an action it should not
    public void Fails_for_each_kind_of_mistake(string answer, string tool, int proposals) =>
        Assert.False(Scorer.Score(Case, answer, [tool], proposals).Passed);

    [Fact]
    public void Report_names_the_file_after_the_model_and_handles_no_results()
    {
        var reply = new CopilotReply("a", [], [], 0, 0, 0, "qwen3:8b");
        var results = new List<EvalResult> { new(Case, new EvalScore(true, true, true, []), reply, null) };

        Assert.Equal("qwen3-8b.md", EvalReport.FileName(results));
        Assert.Equal("1/1 (100%)", EvalReport.Share(results, s => s.Passed));
        Assert.Equal("0/0 (0%)", EvalReport.Share([], s => s.Passed));
    }
}
