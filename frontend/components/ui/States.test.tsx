import { fireEvent, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { Button } from "./Button";
import { EmptyState } from "./EmptyState";
import { ErrorState } from "./ErrorState";
import { SectionHeader } from "./SectionHeader";
import { Skeleton } from "./Skeleton";
import { renderWithLocale } from "./test-utils";

describe("Skeleton", () => {
  it("announces a busy loading status", () => {
    renderWithLocale(<Skeleton lines={3} />);
    const status = screen.getByRole("status", { name: "Loading" });
    expect(status).toHaveAttribute("aria-busy", "true");
    expect(status.children).toHaveLength(3);
  });

  it("renders a single block when sized by className", () => {
    renderWithLocale(<Skeleton className="h-24" />);
    expect(screen.getByRole("status").children).toHaveLength(1);
  });
});

describe("EmptyState", () => {
  it("renders title, body and action", () => {
    renderWithLocale(<EmptyState title="Nothing yet" body="Play a game first." action={<Button>Link account</Button>} />);
    expect(screen.getByText("Nothing yet")).toBeInTheDocument();
    expect(screen.getByText("Play a game first.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Link account" })).toBeInTheDocument();
  });
});

describe("ErrorState", () => {
  it("is announced as an alert and retries on click", () => {
    const onRetry = vi.fn();
    renderWithLocale(<ErrorState message="Could not load." onRetry={onRetry} />);
    expect(screen.getByRole("alert")).toHaveTextContent("Could not load.");
    fireEvent.click(screen.getByRole("button", { name: "Try again" }));
    expect(onRetry).toHaveBeenCalledOnce();
  });

  it("omits the retry button when there is nothing to retry", () => {
    renderWithLocale(<ErrorState message="Gone." />);
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });
});

describe("SectionHeader", () => {
  it("renders the requested heading level", () => {
    renderWithLocale(<SectionHeader as="h3" title="Key moments" description="Most impactful decisions" />);
    expect(screen.getByRole("heading", { level: 3, name: "Key moments" })).toBeInTheDocument();
    expect(screen.getByText("Most impactful decisions")).toBeInTheDocument();
  });
});
