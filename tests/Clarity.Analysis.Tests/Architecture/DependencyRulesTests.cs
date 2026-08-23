using System.Reflection;
using Clarity.Analysis;
using Xunit;

namespace Clarity.Analysis.Tests.Architecture;

/// <summary>
/// Enforces the module dependency graph from Project Spec §21.1: Clarity.Analysis is the pure,
/// deterministic analysis-engine library and must stay free of persistence, web/host, and AI-SDK
/// dependencies so it remains testable as plain C# with zero framework attachment (Spec §21).
/// A forbidden reference here is a build/test failure, not a documentation note.
/// </summary>
public sealed class DependencyRulesTests
{
    // Class1 is the scaffolded placeholder type in Clarity.Analysis (Phase 1 adds no business
    // logic there yet) — it anchors Assembly resolution to the real compiled assembly under test.
    private static readonly Assembly AnalysisAssembly = typeof(Class1).Assembly;

    private static readonly string[] ForbiddenAssemblyNames =
    [
        "Clarity.Api",
        "Clarity.Persistence",
        "Clarity.AiCoach"
    ];

    // Substrings that indicate an HTTP client or AI SDK dependency has leaked into the analysis
    // engine. Clarity.Analysis must remain a pure, deterministic library (Principle 4 / Spec
    // §21.1) — it is never allowed to make network calls or invoke an LLM directly.
    private static readonly string[] ForbiddenAssemblyNameSubstrings =
    [
        "Http",
        "RestSharp",
        "Flurl",
        "Anthropic",
        "OpenAI",
        "Azure.AI",
        "Microsoft.Extensions.AI",
        "SemanticKernel"
    ];

    [Fact]
    public void ClarityAnalysis_DoesNotReference_ForbiddenAssemblies()
    {
        var referencedNames = AnalysisAssembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is not null)
            .Cast<string>()
            .ToList();

        foreach (var forbidden in ForbiddenAssemblyNames)
        {
            Assert.DoesNotContain(
                referencedNames,
                name => string.Equals(name, forbidden, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void ClarityAnalysis_DoesNotReference_HttpOrAiSdkAssemblies()
    {
        var referencedNames = AnalysisAssembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .Where(name => name is not null)
            .Cast<string>()
            .ToList();

        foreach (var name in referencedNames)
        {
            foreach (var forbiddenSubstring in ForbiddenAssemblyNameSubstrings)
            {
                Assert.False(
                    name.Contains(forbiddenSubstring, StringComparison.OrdinalIgnoreCase),
                    $"Clarity.Analysis references '{name}', which looks like an HTTP client or AI SDK dependency.");
            }
        }
    }
}
