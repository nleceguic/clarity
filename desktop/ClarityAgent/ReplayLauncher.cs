using System.Diagnostics;

namespace ClarityAgent;

public interface IReplayLauncher
{
    void Launch(string filePath);
}

/// <summary>
/// Hands a .rofl file off to the OS's default file-association handler -- the same thing that
/// happens when a user double-clicks the file in Explorer. No .rofl-specific League client
/// command-line flag is used: no genuinely documented, stable timestamp-seek launch parameter
/// was found, so this always opens at the replay's start and the user seeks manually (see
/// desktop/README.md). This never opens or reads the file's contents itself.
/// </summary>
public sealed class ReplayLauncher : IReplayLauncher
{
    public void Launch(string filePath)
    {
        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException("Replay file not found.", filePath);
        }

        using var process = Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
    }
}
