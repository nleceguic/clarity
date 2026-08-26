using Clarity.Analysis.Decisions;
using Clarity.Domain.Enums;
using static Clarity.Analysis.Tests.Decisions.DecisionTestFixtures;

namespace Clarity.Analysis.Tests.Decisions;

public sealed class ConversionOfAdvantageDetectorTests
{
    [Fact]
    public void Detect_KillFollowedByObserverSecuredObjectiveWithinWindow_ReturnsConversionCandidate()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000), Frame(660_000, 9500, 4200));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 5050, 5050));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var timeline = Timeline(
            [jungler, ally, victim],
            [
                Kill(600_000, killerId: 2, victimId: 7, x: 5000, y: 5000), // teammate's kill — trigger
                Monster(665_000, killerId: 1, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200), // observer converts it into an objective
            ]);

        var results = ConversionOfAdvantageDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        var candidate = Assert.Single(results);
        Assert.Equal(DecisionPointType.ConversionOfAdvantage, candidate.Type);
        Assert.Equal(660_000, candidate.TimestampMs);
    }

    [Fact]
    public void Detect_SameCategoryChain_KillFollowedByAnotherKill_IsNotConversion()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 5050, 5050));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var victim2 = Series(8, 200, "BOTTOM", "Jinx", Frame(650_000, 5100, 5100));
        var timeline = Timeline(
            [jungler, ally, victim, victim2],
            [
                Kill(600_000, killerId: 2, victimId: 7, x: 5000, y: 5000),
                Kill(650_000, killerId: 1, victimId: 8, x: 5100, y: 5100), // another kill — same category, not a conversion
            ]);

        var results = ConversionOfAdvantageDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_ConversionOutsideTimeWindow_IsNotDetected()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000), Frame(750_000, 9500, 4200));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 5050, 5050));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var timeline = Timeline(
            [jungler, ally, victim],
            [
                Kill(600_000, killerId: 2, victimId: 7, x: 5000, y: 5000),
                Monster(750_000, killerId: 1, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200), // 150s later — beyond the 90s window
            ]);

        var results = ConversionOfAdvantageDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        Assert.Empty(results);
    }

    [Fact]
    public void Detect_ObserverNotInvolvedInTheConversionEvent_IsNotDetected()
    {
        var jungler = Series(1, 100, "JUNGLE", "Viego", Frame(600_000, 5000, 5000));
        var ally = Series(2, 100, "MIDDLE", "Ahri", Frame(600_000, 5050, 5050), Frame(650_000, 9500, 4200));
        var victim = Series(7, 200, "MIDDLE", "Zed", Frame(600_000, 5000, 5000));
        var timeline = Timeline(
            [jungler, ally, victim],
            [
                Kill(600_000, killerId: 1, victimId: 7, x: 5000, y: 5000),
                Monster(650_000, killerId: 2, killerTeamId: 100, monsterType: "DRAGON", x: 9500, y: 4200), // teammate secures it, not the observer
            ]);

        var results = ConversionOfAdvantageDetector.Detect(timeline, participantId: 1, excludedTimestamps: new HashSet<long>());

        Assert.Empty(results);
    }
}
