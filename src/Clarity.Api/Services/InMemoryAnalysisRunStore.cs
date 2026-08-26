using System.Collections.Concurrent;

namespace Clarity.Api.Services;

public sealed class InMemoryAnalysisRunStore : IAnalysisRunStore
{
    private readonly ConcurrentDictionary<Guid, AnalysisRunRecord> runs = new();

    public void Save(AnalysisRunRecord record) => runs[record.RunId] = record;

    public AnalysisRunRecord? Get(Guid runId) => runs.GetValueOrDefault(runId);
}
