using Clarity.Analysis.Prevention;
using Clarity.Domain.Entities;

namespace Clarity.Analysis.Tests.Prevention;

public sealed class TrainingGoalTrackerTests
{
    private readonly TrainingGoalTracker _tracker = new();

    [Fact]
    public void Evaluate_ThreeConsecutiveDecreasing_ProposesRetirement()
    {
        var trends = new[] { PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: false);

        Assert.Equal(TrainingGoalTrackingOutcome.ProposeRetirement, outcome);
    }

    [Fact]
    public void Evaluate_OnlyTwoConsecutiveDecreasing_DoesNotPropose()
    {
        var trends = new[] { PatternTrend.Increasing, PatternTrend.Decreasing, PatternTrend.Decreasing };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: false);

        Assert.Equal(TrainingGoalTrackingOutcome.NoChange, outcome);
    }

    [Fact]
    public void Evaluate_ThreeDecreasingButOneStableInterrupts_DoesNotPropose()
    {
        var trends = new[] { PatternTrend.Decreasing, PatternTrend.Stable, PatternTrend.Decreasing };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: false);

        Assert.Equal(TrainingGoalTrackingOutcome.NoChange, outcome);
    }

    [Fact]
    public void Evaluate_MoreThanWindowAllDecreasing_StillProposes()
    {
        var trends = new[] { PatternTrend.Increasing, PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: false);

        Assert.Equal(TrainingGoalTrackingOutcome.ProposeRetirement, outcome);
    }

    [Fact]
    public void Evaluate_SustainedDecreasingButAlreadyProposed_DoesNotRePropose()
    {
        var trends = new[] { PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: true);

        Assert.Equal(TrainingGoalTrackingOutcome.NoChange, outcome);
    }

    /// <summary>The required trend-reversal test: a proposal already stands, and the very next recomputation reverses back to Increasing — withdraw it.</summary>
    [Fact]
    public void Evaluate_ProposalStandingAndTrendReversesToIncreasing_WithdrawsProposal()
    {
        var trends = new[] { PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Increasing };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: true);

        Assert.Equal(TrainingGoalTrackingOutcome.WithdrawProposal, outcome);
    }

    [Fact]
    public void Evaluate_ProposalStandingAndTrendGoesStableNotIncreasing_DoesNotWithdraw()
    {
        // Spec's own framing is specifically "reverses back to Increasing" — Stable is not a reversal.
        var trends = new[] { PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Stable };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: true);

        Assert.Equal(TrainingGoalTrackingOutcome.NoChange, outcome);
    }

    [Fact]
    public void Evaluate_ProposalStandingAndTrendStillDecreasing_NoChange()
    {
        var trends = new[] { PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing, PatternTrend.Decreasing };

        var outcome = _tracker.Evaluate(trends, isAlreadyProposedForRetirement: true);

        Assert.Equal(TrainingGoalTrackingOutcome.NoChange, outcome);
    }

    [Fact]
    public void Evaluate_EmptyHistory_NoChange()
    {
        var outcome = _tracker.Evaluate([], isAlreadyProposedForRetirement: false);

        Assert.Equal(TrainingGoalTrackingOutcome.NoChange, outcome);
    }
}
