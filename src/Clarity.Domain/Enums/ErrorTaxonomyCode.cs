namespace Clarity.Domain.Enums;

/// <summary>Per Spec §15.1: the MVP error taxonomy.</summary>
public enum ErrorTaxonomyCode
{
    TempoError,
    PathingError,
    GankError,
    ObjectiveError,
    VisionError,
    InformationError,
    MechanicalError,
    PositioningError,
    OverforceGreed,
    Chase,
    ResetError,
    ResourceAllocationError,
    AdvantageConversionError
}
