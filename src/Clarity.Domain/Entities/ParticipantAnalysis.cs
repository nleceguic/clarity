using Clarity.Domain.ValueObjects;

namespace Clarity.Domain.Entities;

/// <summary>
/// Marks a <see cref="Participant"/> as analyzed by one pair of engine versions. Analysis rows are
/// immutable and a new engine version stores its rows next to the old ones (Spec §11), so whether a
/// participant still needs analysis is "no marker for the current versions", not "no rows at all": a
/// participant can legitimately have no decision points.
/// </summary>
public sealed record ParticipantAnalysis
{
    public required Guid ParticipantId { get; init; }
    public required EngineVersion DecisionEngineVersion { get; init; }
    public required EngineVersion KnowledgeEngineVersion { get; init; }
    public required DateTimeOffset AnalyzedAtUtc { get; init; }
}
