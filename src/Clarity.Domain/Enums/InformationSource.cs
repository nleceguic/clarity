namespace Clarity.Domain.Enums;

/// <summary>Per Spec §13.2: deterministic Timeline-derived inputs to the Player Knowledge Engine.</summary>
public enum InformationSource
{
    Vision,
    Event,
    Teammate,
    Self,
    Inference
}
