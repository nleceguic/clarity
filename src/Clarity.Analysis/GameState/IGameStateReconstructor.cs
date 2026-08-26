using Clarity.Analysis.GameState.Models;

namespace Clarity.Analysis.GameState;

public interface IGameStateReconstructor
{
    /// <summary>
    /// Pure — no I/O, no database access, no network calls. Same input always produces the same
    /// output. Throws GameStateReconstructionException only for genuinely malformed JSON (the
    /// raw payloads were already successfully parsed once by Phase 4's RiotApiClient before
    /// storage, so a failure here signals real data corruption, not an expected outcome).
    /// </summary>
    ReconstructedTimeline Reconstruct(string rawTimelineJson, string rawMatchJson);
}
