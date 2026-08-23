namespace Clarity.Domain.Enums;

/// <summary>
/// Per Spec Appendix B: every metric in Clarity is labelled with how certain it is,
/// so the product never silently overstates its own certainty (Principle 3).
/// </summary>
public enum MetricClassification
{
    Deterministic,
    Estimated,
    Inferred,
    AiInterpreted,
    Unavailable
}
