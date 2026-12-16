export type ConfidenceLevel = "high" | "medium" | "low";

// Same cut points the analysis engine already uses: below 0.60 is low-confidence information
// (ErrorClassifier.LowConfidenceInformationErrorThreshold), 0.70 and up is a high-confidence read
// (StrengthClassifier.HighConfidenceInformedReadThreshold).
export const HIGH_CONFIDENCE_MIN = 0.7;
export const MEDIUM_CONFIDENCE_MIN = 0.6;

export function confidenceLevel(value: number): ConfidenceLevel {
  if (value >= HIGH_CONFIDENCE_MIN) return "high";
  if (value >= MEDIUM_CONFIDENCE_MIN) return "medium";
  return "low";
}
