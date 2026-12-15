using Hangfire;
using Hangfire.Common;
using Hangfire.States;

namespace Clarity.Api.IntegrationTests.Fakes;

/// <summary>Records the jobs the API enqueues instead of writing them to Hangfire's storage.</summary>
public sealed class RecordingBackgroundJobClient : IBackgroundJobClient
{
    public List<Job> Jobs { get; } = [];

    public bool FailOnCreate { get; set; }

    /// <summary>The run ids passed to <c>IAnalysisRunJob.ExecuteAsync</c>, in enqueue order.</summary>
    public IEnumerable<Guid> EnqueuedRunIds => Jobs.Select(j => (Guid)j.Args[0]);

    public string Create(Job job, IState state)
    {
        if (FailOnCreate)
        {
            throw new InvalidOperationException("Simulated Hangfire storage failure.");
        }

        Jobs.Add(job);
        return Jobs.Count.ToString();
    }

    public bool ChangeState(string jobId, IState state, string expectedState) => true;
}
