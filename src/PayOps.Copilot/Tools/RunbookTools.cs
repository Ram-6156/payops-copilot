using System.ComponentModel;
using PayOps.Copilot.Rag;

namespace PayOps.Copilot.Tools;

/// <summary>Scoped per request, so SourcesUsed lists the runbooks this one answer was based on.</summary>
public class RunbookTools(RunbookStore store)
{
    public List<string> SourcesUsed { get; } = [];

    [Description("Searches the operations runbooks and returns the most relevant sections with their source file. Call it before recommending any action.")]
    public async Task<List<RunbookHit>> SearchRunbooks(
        [Description("What to look up, for example 'payouts failing invalid account'.")] string query)
    {
        var hits = await store.SearchAsync(query);
        SourcesUsed.AddRange(hits.Select(h => h.Source).Except(SourcesUsed));
        return hits;
    }
}
