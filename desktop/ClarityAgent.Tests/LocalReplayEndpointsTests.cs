namespace ClarityAgent.Tests;

public sealed class LocalReplayEndpointsTests : IDisposable
{
    private readonly string _tempDirectory =
        Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "ClarityAgentEndpointTests_" + Guid.NewGuid())).FullName;

    public void Dispose() => Directory.Delete(_tempDirectory, recursive: true);

    [Fact]
    public void ParseMatchIds_SplitsCommaSeparatedValues()
    {
        var result = LocalReplayEndpoints.ParseMatchIds("NA1_1,NA1_2, NA1_3");

        Assert.Equal(["NA1_1", "NA1_2", "NA1_3"], result);
    }

    [Fact]
    public void ParseMatchIds_ReturnsEmpty_WhenQueryValueIsNullOrWhitespace()
    {
        Assert.Empty(LocalReplayEndpoints.ParseMatchIds(null));
        Assert.Empty(LocalReplayEndpoints.ParseMatchIds("   "));
    }

    [Fact]
    public void ParseMatchIds_RemovesDuplicates()
    {
        var result = LocalReplayEndpoints.ParseMatchIds("NA1_1,na1_1,NA1_2");

        Assert.Equal(["NA1_1", "NA1_2"], result);
    }

    [Fact]
    public void BuildAvailabilityResponse_MarksMatchesWithLocalFilesAsAvailable()
    {
        File.WriteAllText(Path.Combine(_tempDirectory, "NA1-111.rofl"), string.Empty);
        var locator = new ReplayFileLocator(_tempDirectory);

        var response = LocalReplayEndpoints.BuildAvailabilityResponse(["NA1_111", "NA1_222"], locator);

        Assert.True(response["NA1_111"]);
        Assert.False(response["NA1_222"]);
    }

    [Fact]
    public void TryGetReplayPath_ReturnsFilePath_WhenMatchIdHasLocalFile()
    {
        var expectedPath = Path.Combine(_tempDirectory, "NA1-111.rofl");
        File.WriteAllText(expectedPath, string.Empty);
        var locator = new ReplayFileLocator(_tempDirectory);

        var found = LocalReplayEndpoints.TryGetReplayPath("NA1_111", locator, out var filePath);

        Assert.True(found);
        Assert.Equal(expectedPath, filePath);
    }

    [Fact]
    public void TryGetReplayPath_ReturnsFalse_WhenNoLocalFileMatches()
    {
        var locator = new ReplayFileLocator(_tempDirectory);

        var found = LocalReplayEndpoints.TryGetReplayPath("NA1_999", locator, out var filePath);

        Assert.False(found);
        Assert.Null(filePath);
    }
}
