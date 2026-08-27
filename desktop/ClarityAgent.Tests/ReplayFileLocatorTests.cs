namespace ClarityAgent.Tests;

public sealed class ReplayFileLocatorTests : IDisposable
{
    private readonly string _tempDirectory =
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ClarityAgentTests_" + Guid.NewGuid())).FullName;

    public void Dispose() => Directory.Delete(_tempDirectory, recursive: true);

    [Fact]
    public void FindReplays_ReturnsEmptyList_WhenDirectoryDoesNotExist()
    {
        var locator = new ReplayFileLocator(Path.Combine(_tempDirectory, "does-not-exist"));

        var result = locator.FindReplays();

        Assert.Empty(result);
    }

    [Fact]
    public void FindReplays_ExtractsMatchId_FromStandardRoflFileName()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "NA1-4432157821.rofl"), string.Empty);
        var locator = new ReplayFileLocator(_tempDirectory);

        var replay = Assert.Single(locator.FindReplays());

        Assert.Equal("NA1_4432157821", replay.MatchId);
    }

    [Fact]
    public void FindReplays_NormalizesLowercasePlatformCode()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "euw1-9988776655.rofl"), string.Empty);
        var locator = new ReplayFileLocator(_tempDirectory);

        var replay = Assert.Single(locator.FindReplays());

        Assert.Equal("EUW1_9988776655", replay.MatchId);
    }

    [Fact]
    public void FindReplays_SupportsPlatformCodesWithoutTrailingDigit()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "KR-123456.rofl"), string.Empty);
        var locator = new ReplayFileLocator(_tempDirectory);

        var replay = Assert.Single(locator.FindReplays());

        Assert.Equal("KR_123456", replay.MatchId);
    }

    [Fact]
    public void FindReplays_SkipsFilesThatDoNotMatchTheNamingConvention()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "not-a-replay.rofl"), string.Empty);
        File.WriteAllText(Path.Combine(_tempDirectory, "notes.txt"), string.Empty);
        var locator = new ReplayFileLocator(_tempDirectory);

        Assert.Empty(locator.FindReplays());
    }

    [Fact]
    public void FindReplays_ReturnsOneEntryPerMatchingFile()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "NA1-111.rofl"), string.Empty);
        File.WriteAllText(Path.Combine(_tempDirectory, "NA1-222.rofl"), string.Empty);
        var locator = new ReplayFileLocator(_tempDirectory);

        Assert.Equal(2, locator.FindReplays().Count);
    }

    [Fact]
    public void FindReplays_DoesNotReadFileContents()
    {
        // The file contains bytes that are not a valid .rofl structure -- if the locator ever
        // tried to parse it, this would throw. Passing proves only metadata was inspected.
        File.WriteAllBytes(Path.Combine(_tempDirectory, "NA1-333.rofl"), [0xDE, 0xAD, 0xBE, 0xEF]);
        var locator = new ReplayFileLocator(_tempDirectory);

        var replay = Assert.Single(locator.FindReplays());

        Assert.Equal("NA1_333", replay.MatchId);
        Assert.Equal(4, replay.SizeBytes);
    }
}
