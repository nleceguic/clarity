using Clarity.Analysis.Decisions;
using Clarity.Analysis.Knowledge;
using Clarity.Persistence.Repositories;

namespace Clarity.Worker.Analysis;

/// <summary>
/// The engine versions this Worker build analyzes with. Bumping either one makes every analyzed match
/// pending again: the next hourly job or sync reanalyzes it and stores the new version's rows next to
/// the old ones (Spec §11), and reads switch to the new version.
/// </summary>
public static class CurrentAnalysisVersions
{
    public static readonly AnalysisEngineVersions Value =
        new(DecisionPointDetector.CurrentEngineVersion, PlayerKnowledgeEngine.CurrentEngineVersion);
}
