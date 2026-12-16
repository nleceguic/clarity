import { act, fireEvent, render, screen } from "@testing-library/react";
import { describe, expect, it, vi } from "vitest";
import { Tabs } from "./Tabs";
import { Tooltip } from "./Tooltip";

describe("Tooltip", () => {
  function setup() {
    render(
      <Tooltip content="Explains the score">
        <button type="button">Trigger</button>
      </Tooltip>,
    );
    return { trigger: screen.getByRole("button", { name: "Trigger" }), tip: screen.getByRole("tooltip", { hidden: true }) };
  }

  it("links the trigger to the tooltip with aria-describedby", () => {
    const { trigger, tip } = setup();
    expect(trigger).toHaveAttribute("aria-describedby", tip.id);
    expect(trigger).toHaveAccessibleDescription("Explains the score");
  });

  it("opens on keyboard focus and closes on blur", () => {
    const { trigger, tip } = setup();
    expect(tip).not.toBeVisible();
    act(() => trigger.focus());
    expect(tip).toBeVisible();
    act(() => trigger.blur());
    expect(tip).not.toBeVisible();
  });

  it("opens on hover and is dismissed with Escape", () => {
    const { trigger, tip } = setup();
    fireEvent.mouseEnter(trigger.parentElement!);
    expect(tip).toBeVisible();
    fireEvent.keyDown(document, { key: "Escape" });
    expect(tip).not.toBeVisible();
  });
});

describe("Tabs", () => {
  const items = [
    { id: "a", label: "Overview", panel: <p>Overview panel</p> },
    { id: "b", label: "Decisions", panel: <p>Decisions panel</p> },
    { id: "c", label: "Timeline", panel: <p>Timeline panel</p> },
  ];

  it("wires tabs to panels with ARIA and a roving tabindex", () => {
    render(<Tabs label="Report" items={items} />);
    expect(screen.getByRole("tablist", { name: "Report" })).toBeInTheDocument();
    const [first, second] = screen.getAllByRole("tab");
    expect(first).toHaveAttribute("aria-selected", "true");
    expect(first).toHaveAttribute("tabindex", "0");
    expect(second).toHaveAttribute("tabindex", "-1");
    expect(screen.getByRole("tabpanel", { name: "Overview" })).toHaveTextContent("Overview panel");
  });

  it("moves selection and focus with arrow keys, Home and End", () => {
    const onChange = vi.fn();
    render(<Tabs label="Report" items={items} onChange={onChange} />);
    const tabs = screen.getAllByRole("tab");
    act(() => tabs[0].focus());
    fireEvent.keyDown(tabs[0], { key: "ArrowRight" });
    expect(tabs[1]).toHaveAttribute("aria-selected", "true");
    expect(tabs[1]).toHaveFocus();
    fireEvent.keyDown(tabs[1], { key: "End" });
    expect(tabs[2]).toHaveFocus();
    fireEvent.keyDown(tabs[2], { key: "ArrowRight" });
    expect(tabs[0]).toHaveFocus();
    fireEvent.keyDown(tabs[0], { key: "ArrowLeft" });
    expect(tabs[2]).toHaveAttribute("aria-selected", "true");
    expect(onChange).toHaveBeenLastCalledWith("c");
    expect(screen.getByRole("tabpanel", { name: "Timeline" })).toBeVisible();
  });

  it("selects a tab on click", () => {
    render(<Tabs label="Report" items={items} />);
    fireEvent.click(screen.getByRole("tab", { name: "Decisions" }));
    expect(screen.getByRole("tabpanel", { name: "Decisions" })).toHaveTextContent("Decisions panel");
  });
});
