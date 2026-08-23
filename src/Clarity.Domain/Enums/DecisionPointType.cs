namespace Clarity.Domain.Enums;

/// <summary>Per Spec §14.1: MVP decision point types (jungle-first).</summary>
public enum DecisionPointType
{
    Gank,
    Countergank,
    Invade,
    Counterjungle,
    Recall,
    ObjectiveContest,
    Dive,
    Chase,
    RotationPathing,
    Reset,
    TempoDecision,
    ConversionOfAdvantage
}
