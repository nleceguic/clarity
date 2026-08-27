using System.Text.Json;
using Xunit;

namespace Clarity.Api.IntegrationTests.OpenApi;

/// <summary>
/// Generates the live OpenAPI document (Swashbuckle, Phase 14 step 3) and diffs it against a
/// committed snapshot — catches accidental breaking changes to the API surface in CI. To
/// intentionally update the snapshot after a deliberate API change: run this test, copy the
/// "ACTUAL (normalized)" content written to <c>swagger.v1.actual.json</c> next to the snapshot file
/// over <c>swagger.v1.json</c>, and re-run to confirm it passes.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class OpenApiSnapshotTests(ClarityApiFactory factory) : IClassFixture<ClarityApiFactory>
{
    private static readonly string SnapshotPath = Path.Combine(AppContext.BaseDirectory, "OpenApi", "Snapshots", "swagger.v1.json");

    [Fact]
    public async Task SwaggerJson_MatchesCommittedSnapshot()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync("/swagger/v1/swagger.json");
        response.EnsureSuccessStatusCode();

        var actualJson = await response.Content.ReadAsStringAsync();
        var normalizedActual = Normalize(actualJson);

        Directory.CreateDirectory(Path.GetDirectoryName(SnapshotPath)!);

        if (!File.Exists(SnapshotPath))
        {
            await File.WriteAllTextAsync(SnapshotPath + ".actual.json", normalizedActual);
            Assert.Fail($"No committed snapshot at '{SnapshotPath}'. Wrote the current output to '{SnapshotPath}.actual.json' for review.");
        }

        var committedJson = await File.ReadAllTextAsync(SnapshotPath);
        var normalizedCommitted = Normalize(committedJson);

        if (normalizedActual != normalizedCommitted)
        {
            var actualPath = SnapshotPath + ".actual.json";
            await File.WriteAllTextAsync(actualPath, normalizedActual);
            Assert.Fail(
                "The generated OpenAPI document no longer matches the committed snapshot — this means the API " +
                $"surface changed. Wrote the new output to '{actualPath}' for review; if the change is intentional, " +
                "replace the committed snapshot with it.");
        }
    }

    private static string Normalize(string json)
    {
        using var document = JsonDocument.Parse(json);
        return JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
    }
}
