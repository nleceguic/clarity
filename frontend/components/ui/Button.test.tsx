import { fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { Button } from "./Button";

describe("Button", () => {
  it("defaults to type=button so it never submits a form by accident", () => {
    render(<Button>Save</Button>);
    expect(screen.getByRole("button", { name: "Save" })).toHaveAttribute("type", "button");
  });

  it("applies the variant's token classes", () => {
    render(
      <>
        <Button>Primary</Button>
        <Button variant="secondary">Secondary</Button>
        <Button variant="ghost">Ghost</Button>
      </>,
    );
    expect(screen.getByRole("button", { name: "Primary" })).toHaveClass("bg-accent", "text-on-accent");
    expect(screen.getByRole("button", { name: "Secondary" })).toHaveClass("border-line-strong", "bg-raised");
    expect(screen.getByRole("button", { name: "Ghost" })).toHaveClass("text-fg-secondary");
  });

  it("does not fire onClick while disabled", () => {
    const onClick = vi.fn();
    render(
      <Button disabled onClick={onClick}>
        Save
      </Button>,
    );
    fireEvent.click(screen.getByRole("button", { name: "Save" }));
    expect(onClick).not.toHaveBeenCalled();
  });

  it("shows a visible focus ring", () => {
    render(<Button>Save</Button>);
    expect(screen.getByRole("button")).toHaveClass("focus-visible:outline-focus");
  });
});
