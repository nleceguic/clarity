using Clarity.ChampionAdvisor;

namespace Clarity.ChampionAdvisor.Tests;

public sealed class ChampionReferenceDataTests
{
    [Fact]
    public void Champions_SeedsBetweenFifteenAndTwentyEntries()
    {
        Assert.InRange(ChampionReferenceData.Champions.Count, 15, 20);
    }

    [Fact]
    public void Champions_EveryChampionIdIsUnique()
    {
        var ids = ChampionReferenceData.Champions.Select(c => c.ChampionId).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Champions_EveryCharacteristicAndMetaStrengthIsWithinZeroToOne()
    {
        foreach (var champion in ChampionReferenceData.Champions)
        {
            Assert.InRange(champion.MechanicalDifficulty, 0m, 1m);
            Assert.InRange(champion.MacroComplexity, 0m, 1m);
            Assert.InRange(champion.SkillshotDependency, 0m, 1m);
            Assert.InRange(champion.ComboComplexity, 0m, 1m);
            Assert.InRange(champion.TeamDependency, 0m, 1m);
            Assert.InRange(champion.ScalingCurve, 0m, 1m);
            Assert.InRange(champion.SnowballPotential, 0m, 1m);
            Assert.InRange(champion.MetaStrength, 0m, 1m);
            Assert.Equal(ChampionReferenceData.CurrentPatchVersion, champion.PatchVersion);
        }
    }

    [Fact]
    public void ToChampionProfileEntity_MapsEveryFieldWithoutTransformation()
    {
        var characteristics = ChampionReferenceData.Champions[0];
        var reviewedAt = DateTimeOffset.UtcNow;

        var entity = ChampionReferenceData.ToChampionProfileEntity(characteristics, reviewedAt);

        Assert.NotEqual(Guid.Empty, entity.Id);
        Assert.Equal(characteristics.ChampionId, entity.ChampionId);
        Assert.Equal(characteristics.ChampionName, entity.ChampionName);
        Assert.Equal(characteristics.PatchVersion, entity.PatchVersion);
        Assert.Equal(characteristics.MechanicalDifficulty, entity.MechanicalDifficulty);
        Assert.Equal(characteristics.ComboComplexity, entity.ComboComplexity);
        Assert.Equal(characteristics.MetaStrength, entity.MetaStrength);
        Assert.Equal(reviewedAt, entity.LastReviewedAtUtc);
    }
}
