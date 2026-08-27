using System.Text.RegularExpressions;

namespace ClarityAgent;

/// <summary>
/// A single locally-available replay file. Everything here comes from the OS's own file
/// listing (name, size, last-write time) -- the file's binary contents are never opened.
/// </summary>
public sealed record LocalReplay(string MatchId, string FilePath, long SizeBytes, DateTime LastModifiedUtc);

public interface IReplayFileLocator
{
    IReadOnlyList<LocalReplay> FindReplays();
}

/// <summary>
/// Scans a League "Replays" directory for .rofl files and matches each one to a Riot match ID
/// using the filename alone. Riot's client names replays "{PlatformId}-{GameId}.rofl" (e.g.
/// "NA1-4432157821.rofl"), which maps directly to the "{PLATFORM}_{GAMEID}" match ID format
/// used elsewhere in this codebase (Clarity.Domain's Match.RiotMatchId).
/// This is a best-effort, filename-only heuristic -- see desktop/README.md for the assumption
/// this rests on and how to confirm it against a real Replays folder.
/// </summary>
public sealed class ReplayFileLocator(string replaysDirectory) : IReplayFileLocator
{
    private static readonly Regex RoflFileNamePattern =
        new(@"^(?<platform>[A-Za-z0-9]+)-(?<gameId>\d+)\.rofl$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string GetDefaultReplaysDirectory() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "League of Legends", "Replays");

    public IReadOnlyList<LocalReplay> FindReplays()
    {
        if (!Directory.Exists(replaysDirectory))
        {
            return [];
        }

        var results = new List<LocalReplay>();
        foreach (var filePath in Directory.EnumerateFiles(replaysDirectory, "*.rofl"))
        {
            var match = RoflFileNamePattern.Match(Path.GetFileName(filePath));
            if (!match.Success)
            {
                continue;
            }

            var matchId = $"{match.Groups["platform"].Value.ToUpperInvariant()}_{match.Groups["gameId"].Value}";
            var fileInfo = new FileInfo(filePath);
            results.Add(new LocalReplay(matchId, filePath, fileInfo.Length, fileInfo.LastWriteTimeUtc));
        }

        return results;
    }
}
