using Clarity.Analysis.GameState.Models;
using Clarity.Analysis.Knowledge.Models;

namespace Clarity.Analysis.Knowledge;

public interface IPlayerKnowledgeEngine
{
    /// <summary>
    /// Pure — no I/O. Returns, per subject per frame timestamp across the whole match, what
    /// <paramref name="participantId"/> could reasonably have known (Spec §13). Covers at
    /// minimum: enemy jungler position/last-seen, enemy jungler summoner spell availability, and
    /// enemy ward presence near the observer's own position.
    /// </summary>
    IReadOnlyList<KnowledgeObservation> DeriveKnowledgeStates(ReconstructedTimeline timeline, int participantId);

    /// <summary>
    /// Same computation, evaluated at exactly the given timestamps instead of every observer
    /// frame boundary — lets a caller query an arbitrary in-between instant (e.g. Spec §13.3's
    /// worked example queries mid-frame, at 21:04, not on a per-minute boundary) without changing
    /// what "last known" means: a sighting only decays into LAST_KNOWN once queried after the
    /// instant it happened, exactly as it would at any frame-aligned timestamp.
    /// </summary>
    IReadOnlyList<KnowledgeObservation> DeriveKnowledgeStates(
        ReconstructedTimeline timeline, int participantId, IReadOnlyList<long> queryTimestamps);
}
