using Clarity.Domain.ValueObjects;

namespace Clarity.Analysis.Decisions;

public interface IDecisionQualityClassifier
{
    /// <summary>
    /// Pure — no I/O, no outcome/result parameter of any kind (Spec §14.3: quality is derived
    /// deterministically from the observable-score, never from what actually happened).
    /// </summary>
    DecisionQuality Classify(Confidence observableScore, Confidence classificationConfidence);
}
