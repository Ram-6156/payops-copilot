using Hangfire;
using Hangfire.Common;
using Hangfire.States;

namespace PayOps.Tests;

/// <summary>Records Hangfire jobs instead of running them.</summary>
internal sealed class FakeJobs : IBackgroundJobClient
{
    public List<Job> Created { get; } = [];
    public string Create(Job job, IState state) { Created.Add(job); return Created.Count.ToString(); }
    public bool ChangeState(string jobId, IState state, string expectedState) => true;
}
