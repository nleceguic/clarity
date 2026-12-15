namespace Clarity.Ingestion.Runs;

/// <summary>
/// The Hangfire job contract between the two processes: Clarity.Api enqueues it by this interface and
/// Clarity.Worker resolves its implementation. It lives here because both processes reference this
/// assembly and Hangfire stores the job's type name. Renaming or moving it strands already-queued jobs.
/// </summary>
public interface IAnalysisRunJob
{
    /// <summary>Executes the persisted run <paramref name="runId"/>. Does nothing if the run is missing or no longer active.</summary>
    Task ExecuteAsync(Guid runId, CancellationToken cancellationToken);
}
