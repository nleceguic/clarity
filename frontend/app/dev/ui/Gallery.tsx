"use client";

// Internal review page for the design-system primitives; never rendered in production, so the
// sample copy here is not translated.
import { useState, type ReactNode } from "react";
import type { DecisionQualityLevel } from "@/lib/api-client";
import {
  Badge,
  Button,
  Card,
  ConfidenceBadge,
  EmptyState,
  ErrorState,
  ProgressBar,
  QualityBadge,
  ResultBadge,
  SectionHeader,
  Skeleton,
  StatTile,
  Tabs,
  Tooltip,
} from "@/components/ui";
import { cssVar, type TokenName } from "@/lib/theme";

const LEVELS: DecisionQualityLevel[] = ["Excellent", "Good", "Neutral", "Questionable", "Bad", "Critical"];

const SWATCHES: TokenName[] = [
  "canvas",
  "raised",
  "overlay",
  "line",
  "lineStrong",
  "fg",
  "fgSecondary",
  "fgMuted",
  "accent",
  "accentFg",
  "focus",
  "success",
  "warning",
  "danger",
  "info",
  "confidenceHigh",
  "confidenceMedium",
  "confidenceLow",
];

function Row({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-3">
      <h3 className="text-xs font-medium uppercase tracking-wide text-fg-muted">{title}</h3>
      <div className="flex flex-wrap items-center gap-3">{children}</div>
    </div>
  );
}

function ThemePanel({ theme }: { theme: "dark" | "light" }) {
  const [retries, setRetries] = useState(0);
  return (
    <section data-theme={theme} data-testid={`panel-${theme}`} className="flex flex-col gap-8 rounded-xl bg-canvas p-6 text-fg">
      <SectionHeader as="h2" title={theme === "dark" ? "Dark theme" : "Light theme"} description="Every primitive, rendered with this theme's tokens." />

      <Row title="Tokens">
        {SWATCHES.map((name) => (
          <span key={name} className="flex items-center gap-1.5 text-xs text-fg-secondary">
            <span className="size-4 rounded border border-line-strong" style={{ backgroundColor: cssVar(name) }} />
            {name}
          </span>
        ))}
      </Row>

      <Row title="Button">
        <Button>Analyze match</Button>
        <Button variant="secondary">Secondary</Button>
        <Button variant="ghost">Ghost</Button>
        <Button size="sm">Small</Button>
        <Button disabled>Disabled</Button>
      </Row>

      <Row title="Badge">
        <Badge>Neutral</Badge>
        <Badge tone="accent">Accent</Badge>
        <Badge tone="success">Success</Badge>
        <Badge tone="warning">Warning</Badge>
        <Badge tone="danger">Danger</Badge>
        <Badge tone="info">Info</Badge>
      </Row>

      <Row title="QualityBadge">
        {LEVELS.map((level, i) => (
          <QualityBadge key={level} level={level} confidence={{ value: [0.86, 0.64, 0.41][i % 3] }} />
        ))}
      </Row>

      <Row title="ConfidenceBadge · ResultBadge">
        <ConfidenceBadge value={0.86} />
        <ConfidenceBadge value={0.64} />
        <ConfidenceBadge value={0.31} />
        <ConfidenceBadge level="medium" />
        <ResultBadge win />
        <ResultBadge win={false} />
      </Row>

      <Row title="StatTile">
        <div className="grid w-full grid-cols-1 gap-3 sm:grid-cols-3">
          <StatTile label="Winrate" value="54%" hint="27 of 50 games" />
          <StatTile label="Decision quality" value="61" hint="Across 14 matches" confidence={<ConfidenceBadge value={0.62} />} />
          <StatTile label="Most improved" value={null} unavailableReason="No improving pattern yet" />
        </div>
      </Row>

      <Row title="ProgressBar">
        <div className="grid w-full gap-3 sm:grid-cols-3">
          <ProgressBar label="Goal progress" value={0.64} />
          <ProgressBar label="Vision score share" value={0.22} color="warning" />
          <ProgressBar label="Objective control" value={null} />
        </div>
      </Row>

      <Row title="Tooltip">
        <Tooltip content="Confidence reflects how much of the game state was observable.">
          <Button variant="secondary">Hover or focus me</Button>
        </Tooltip>
        <Tooltip content="Shown below the trigger." side="bottom">
          <Button variant="ghost">Bottom tooltip</Button>
        </Tooltip>
      </Row>

      <Row title="Tabs">
        <Card className="w-full">
          <Tabs
            label="Match report sections"
            items={[
              { id: "overview", label: "Overview", panel: <p className="text-sm text-fg-secondary">Overview panel. Use the arrow keys to move between tabs.</p> },
              { id: "decisions", label: "Decisions", panel: <p className="text-sm text-fg-secondary">Decisions panel.</p> },
              { id: "timeline", label: "Timeline", panel: <p className="text-sm text-fg-secondary">Timeline panel.</p> },
            ]}
          />
        </Card>
      </Row>

      <Row title="Card · Skeleton">
        <div className="grid w-full gap-3 sm:grid-cols-2">
          <Card>
            <SectionHeader as="h3" title="Recurring pattern" description="Affecting 6 of 10 games sampled." action={<Button size="sm" variant="ghost">Details</Button>} />
          </Card>
          <Card>
            <Skeleton lines={3} />
          </Card>
        </div>
      </Row>

      <Row title="EmptyState · ErrorState">
        <div className="grid w-full gap-3">
          <EmptyState title="No matches analyzed yet" body="Link a Riot account and play a ranked jungle game; it appears here once analyzed." action={<Button size="sm">Link account</Button>} />
          <ErrorState message={`Could not load this match right now.${retries ? ` Retried ${retries}×.` : ""}`} onRetry={() => setRetries((n) => n + 1)} />
        </div>
      </Row>
    </section>
  );
}

export function Gallery() {
  return (
    <div className="flex flex-col gap-8">
      <ThemePanel theme="dark" />
      <ThemePanel theme="light" />
    </div>
  );
}
