using System.Reflection;
using Clarity.Contracts.Accounts;
using Xunit;

namespace Clarity.Api.IntegrationTests.Contracts;

/// <summary>
/// Enforces the Project Spec's "never present a bare probability" rule (Phase 14 step 2) for every
/// DTO in Clarity.Contracts, permanently: any <see cref="decimal"/>/<see cref="double"/> property
/// whose name ends in "Score" or "Probability" must have a sibling property named
/// <c>{PropertyName}Confidence</c> on the same type. This runs at the assembly level, so it also
/// covers every future DTO added to Clarity.Contracts, not just the ones this phase introduced.
/// </summary>
public sealed class ConfidencePairingTests
{
    private static readonly Assembly ContractsAssembly = typeof(LinkAccountRequest).Assembly;

    private static readonly Type[] ScoredNumericTypes = [typeof(decimal), typeof(decimal?), typeof(double), typeof(double?)];

    [Fact]
    public void EveryScoreOrProbabilityProperty_HasASiblingConfidenceProperty()
    {
        var violations = new List<string>();

        foreach (var type in ContractsAssembly.GetTypes().Where(t => t.IsPublic))
        {
            var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            var propertyNames = properties.Select(p => p.Name).ToHashSet(StringComparer.Ordinal);

            foreach (var property in properties)
            {
                if (!ScoredNumericTypes.Contains(property.PropertyType))
                {
                    continue;
                }

                var endsInScore = property.Name.EndsWith("Score", StringComparison.Ordinal);
                var endsInProbability = property.Name.EndsWith("Probability", StringComparison.Ordinal);
                if (!endsInScore && !endsInProbability)
                {
                    continue;
                }

                var expectedSibling = property.Name + "Confidence";
                if (!propertyNames.Contains(expectedSibling))
                {
                    violations.Add($"{type.FullName}.{property.Name} has no sibling '{expectedSibling}' property.");
                }
            }
        }

        Assert.True(violations.Count == 0, "Bare probability/score properties found:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void ContractsAssembly_ActuallyContainsAtLeastOnePairedScoreProperty()
    {
        // Guards against the rule above passing vacuously (e.g. if every "Score"/"Probability"
        // property were accidentally removed from Clarity.Contracts) — this test fails loudly if
        // there is nothing left for the pairing rule to actually enforce.
        var hasAtLeastOnePairedScore = ContractsAssembly.GetTypes()
            .Where(t => t.IsPublic)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Any(p => p.Name.EndsWith("Score", StringComparison.Ordinal) || p.Name.EndsWith("Probability", StringComparison.Ordinal));

        Assert.True(hasAtLeastOnePairedScore, "Expected at least one Score/Probability-suffixed property somewhere in Clarity.Contracts.");
    }
}
