namespace ClarityAgent.Tests;

public sealed class ReplayLauncherTests
{
    [Fact]
    public void Launch_ThrowsFileNotFoundException_WhenReplayFileDoesNotExist()
    {
        var launcher = new ReplayLauncher();
        var missingPath = Path.Combine(Path.GetTempPath(), "ClarityAgentTests_" + Guid.NewGuid() + ".rofl");

        Assert.Throws<FileNotFoundException>(() => { launcher.Launch(missingPath); });
    }
}
