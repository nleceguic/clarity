using System.Text.Json;
using System.Text.Json.Nodes;
using Clarity.Analysis.GameState;
using Clarity.Analysis.GameState.Json;

namespace Clarity.Analysis.FixtureTests.GameState;

public sealed class GameStateReconstructorGoldenTests
{
    private static string LoadFile(params string[] relativeParts) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "GameState", .. relativeParts]));

    [Fact]
    public void Reconstruct_FixtureMatch_MatchesGoldenOutput()
    {
        var timelineJson = LoadFile("Fixtures", "timeline.json");
        var matchJson = LoadFile("Fixtures", "match.json");
        var reconstructor = new GameStateReconstructor();

        var result = reconstructor.Reconstruct(timelineJson, matchJson);

        var actualJson = JsonSerializer.Serialize(result, GameStateJsonOptions.Default);
        var goldenJson = LoadFile("Golden", "reconstructed-timeline.golden.json");

        var actualNode = JsonNode.Parse(actualJson);
        var goldenNode = JsonNode.Parse(goldenJson);

        Assert.True(
            JsonNode.DeepEquals(actualNode, goldenNode),
            "Reconstructed output no longer matches the golden fixture. If this is an intentional " +
            "reconstruction rule change, regenerate the golden file per GameState/README.md — do not " +
            $"edit it by hand, and get the diff reviewed before committing.\n\nActual:\n{actualJson}");
    }
}
