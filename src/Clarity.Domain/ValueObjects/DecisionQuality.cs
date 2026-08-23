namespace Clarity.Domain.ValueObjects;

/// <summary>Per Spec §14.3: the six-level decision quality classification.</summary>
public enum DecisionQualityLevel
{
    Critical,
    Bad,
    Questionable,
    Neutral,
    Good,
    Excellent
}

/// <summary>
/// The decision-quality label is always paired with the confidence of the classification that
/// produced it (Spec §14.2 marks the label INFERRED, never asserted outright) — a bare
/// <see cref="DecisionQualityLevel"/> is never allowed to travel without one (Principle 3).
/// </summary>
public sealed record DecisionQuality(DecisionQualityLevel Level, Confidence Confidence);
