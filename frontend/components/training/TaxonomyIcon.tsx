import type { ReactElement, SVGProps } from "react";

const STROKE_PROPS: SVGProps<SVGSVGElement> = {
  viewBox: "0 0 20 20",
  width: 18,
  height: 18,
  fill: "none",
  stroke: "currentColor",
  strokeWidth: 1.5,
  strokeLinecap: "round",
  strokeLinejoin: "round",
};

/** One small hand-drawn icon per `ErrorTaxonomyCode` member (src/Clarity.Domain/Enums/ErrorTaxonomyCode.cs)
 * — purely decorative, no icon-library dependency. */
const ICONS: Record<string, ReactElement> = {
  TempoError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <path d="M10 6v4l3 2" />
    </svg>
  ),
  PathingError: (
    <svg {...STROKE_PROPS}>
      <circle cx="4" cy="16" r="1.5" />
      <circle cx="16" cy="4" r="1.5" />
      <path d="M5.5 15 14.5 5.5" strokeDasharray="2 2" />
    </svg>
  ),
  GankError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <circle cx="10" cy="10" r="2.5" />
      <path d="M10 1v3M10 16v3M1 10h3M16 10h3" />
    </svg>
  ),
  ObjectiveError: (
    <svg {...STROKE_PROPS}>
      <path d="M5 3v14" />
      <path d="M5 4h9l-2.5 3L14 10H5Z" />
    </svg>
  ),
  VisionError: (
    <svg {...STROKE_PROPS}>
      <path d="M2 10s3-5.5 8-5.5S18 10 18 10s-3 5.5-8 5.5S2 10 2 10Z" />
      <circle cx="10" cy="10" r="2.2" />
    </svg>
  ),
  InformationError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <path d="M10 9v5" />
      <circle cx="10" cy="6.3" r="0.2" fill="currentColor" stroke="none" />
    </svg>
  ),
  MechanicalError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="4.5" />
      <circle cx="10" cy="10" r="1.6" fill="currentColor" stroke="none" />
      <path d="M10 2v2.4M10 15.6V18M2 10h2.4M15.6 10H18M4.6 4.6l1.7 1.7M13.7 13.7l1.7 1.7M15.4 4.6l-1.7 1.7M6.3 13.7l-1.7 1.7" />
    </svg>
  ),
  PositioningError: (
    <svg {...STROKE_PROPS}>
      <path d="M10 18s6-5.5 6-10a6 6 0 1 0-12 0c0 4.5 6 10 6 10Z" />
      <circle cx="10" cy="8" r="2" />
    </svg>
  ),
  OverforceGreed: (
    <svg {...STROKE_PROPS}>
      <path d="M10 3 18 17H2Z" />
      <path d="M10 8.5v4" />
      <circle cx="10" cy="14.3" r="0.2" fill="currentColor" stroke="none" />
    </svg>
  ),
  Chase: (
    <svg {...STROKE_PROPS}>
      <path d="M3 10h12" />
      <path d="M11 5l5 5-5 5" />
    </svg>
  ),
  ResetError: (
    <svg {...STROKE_PROPS}>
      <path d="M16 6.5A6.98 6.98 0 0 0 10 3a7 7 0 1 0 6.93 8" />
      <path d="M16 2v5h-5" />
    </svg>
  ),
  ResourceAllocationError: (
    <svg {...STROKE_PROPS}>
      <circle cx="10" cy="10" r="7" />
      <path d="M10 6.5v7M12.3 8a2.3 2.3 0 0 0-2.3-1.3c-1.3 0-2.3.7-2.3 1.7 0 2.3 4.6 1 4.6 3.3 0 1-.9 1.7-2.3 1.7A2.5 2.5 0 0 1 7.7 12" />
    </svg>
  ),
  AdvantageConversionError: (
    <svg {...STROKE_PROPS}>
      <path d="M3 15l5-5 3 3 6-7" />
      <path d="M13 6h4v4" />
    </svg>
  ),
};

const FALLBACK_ICON = (
  <svg {...STROKE_PROPS}>
    <circle cx="10" cy="10" r="2" fill="currentColor" stroke="none" />
  </svg>
);

export function TaxonomyIcon({ taxonomyCode }: { taxonomyCode: string }) {
  return (
    <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-full bg-accent-blue/10 text-primary-blue">
      {ICONS[taxonomyCode] ?? FALLBACK_ICON}
    </span>
  );
}
