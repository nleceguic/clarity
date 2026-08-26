namespace Clarity.Ingestion.MatchIngestion;

/// <summary>Riot returned a response Clarity's Phase 4 DTOs could not parse, for a call the batch cannot proceed without (the match-ID list itself). Individual match/timeline parse failures are logged and skipped instead — see MatchIngestionJob.</summary>
public sealed class MatchIngestionException(string message) : Exception(message);
