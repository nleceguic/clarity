namespace Clarity.Ingestion.MatchIngestion;

public sealed class MatchIngestionOptions
{
    /// <summary>Riot queue IDs treated as "ranked" (Spec's "ranked matches" framing). 420 = Ranked Solo/Duo, 440 = Ranked Flex.</summary>
    public IReadOnlySet<int> RankedQueueIds { get; set; } = new HashSet<int> { 420, 440 };
}
