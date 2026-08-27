namespace ClarityAgent;

/// <summary>
/// Pure request/response logic for the agent's local HTTP endpoints, kept independent of the
/// HTTP host so it can be unit tested without a running server or a real League installation.
/// </summary>
public static class LocalReplayEndpoints
{
    public static IReadOnlyList<string> ParseMatchIds(string? matchIdsQueryValue)
    {
        if (string.IsNullOrWhiteSpace(matchIdsQueryValue))
        {
            return [];
        }

        return matchIdsQueryValue
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyDictionary<string, bool> BuildAvailabilityResponse(
        IReadOnlyList<string> requestedMatchIds, IReplayFileLocator locator)
    {
        var availableMatchIds = locator.FindReplays()
            .Select(replay => replay.MatchId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return requestedMatchIds.ToDictionary(
            matchId => matchId,
            matchId => availableMatchIds.Contains(matchId),
            StringComparer.OrdinalIgnoreCase);
    }

    public static bool TryGetReplayPath(string matchId, IReplayFileLocator locator, out string? filePath)
    {
        var replay = locator.FindReplays()
            .FirstOrDefault(r => string.Equals(r.MatchId, matchId, StringComparison.OrdinalIgnoreCase));

        filePath = replay?.FilePath;
        return replay is not null;
    }
}
