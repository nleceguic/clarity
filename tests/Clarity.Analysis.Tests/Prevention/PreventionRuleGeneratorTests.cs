using Clarity.Analysis.Prevention;
using Clarity.Domain.Enums;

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

    [Fact]
    public void GenerateFromAiHypothesis_English_EmbedsCauseTextVerbatimIncludingItsOwnGoalLine()
    {
        const string causeDescription =
            "This may indicate a lapse in objective timing.\n\n" +
            "Goal: before committing to an objective, check the minimap for enemy jungler presence.";

        var description = PreventionRuleGenerator.GenerateFromAiHypothesis(
            ErrorTaxonomyCode.ObjectiveError, occurrences: 9, gamesSampled: 20,
            causeDescription: causeDescription);

        Assert.Contains("objective error", description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("9x across 20 games", description);
        Assert.Contains(causeDescription, description);
        Assert.Contains("Goal: before committing to an objective, check the minimap for enemy jungler presence.", description);
    }

    [Fact]
    public void GenerateFromAiHypothesis_Spanish_EmbedsCauseTextVerbatimIncludingItsOwnObjetivoLine()
    {
        const string causeDescription =
            "Esto podría indicar resets por costumbre.\n\n" +
            "Objetivo: antes de recallar, comprueba tu oro contra el próximo objeto.";

        var description = PreventionRuleGenerator.GenerateFromAiHypothesis(
            ErrorTaxonomyCode.ResetError, occurrences: 5, gamesSampled: 10,
            causeDescription: causeDescription, locale: "es");

        Assert.Contains("error de reset", description, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("5 veces en 10 partidas", description);
        Assert.Contains(causeDescription, description);
        Assert.Contains("Objetivo: antes de recallar, comprueba tu oro contra el próximo objeto.", description);
    }
}
