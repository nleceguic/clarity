using Clarity.Analysis.Prevention;

namespace Clarity.Analysis.Tests.Prevention;

public sealed class PreventionRuleGeneratorTests
{
    /// <summary>Spec §17.2's RULE #03, verbatim.</summary>
    [Fact]
    public void GenerateRuleDescription_WaveStateNeglectCode_ProducesCanonicalRuleText()
    {
        var description = PreventionRuleGenerator.GenerateRuleDescription(RootCauseRuleLibrary.WaveStateNeglectCode);

        Assert.Equal(
            "Before ganking:\n" +
            "1. Check wave state\n" +
            "2. Check allied CC availability\n" +
            "3. Check enemy jungler information\n" +
            "Require 2 of 3 conditions.\n" +
            "Goal: reduce low-value ganks below 0.5/game.",
            description);
    }

    [Fact]
    public void GenerateRuleDescription_ReactiveVisionCode_ProducesATemplate()
    {
        var description = PreventionRuleGenerator.GenerateRuleDescription(RootCauseRuleLibrary.ReactiveVisionCode);

        Assert.NotNull(description);
        Assert.Contains("ward", description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GenerateRuleDescription_RoutineResetCode_ProducesATemplate()
    {
        var description = PreventionRuleGenerator.GenerateRuleDescription(RootCauseRuleLibrary.RoutineResetCode);

        Assert.NotNull(description);
        Assert.Contains("gold", description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void GenerateRuleDescription_UnknownCode_ReturnsNull()
    {
        var description = PreventionRuleGenerator.GenerateRuleDescription("SOME_UNKNOWN_CODE");

        Assert.Null(description);
    }
}
