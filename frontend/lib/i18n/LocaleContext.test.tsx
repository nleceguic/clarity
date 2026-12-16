import { act, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import { LocaleProvider, useLocale } from "./LocaleContext";

function SwitchToSpanish() {
  const { setLocale } = useLocale();
  return (
    <button type="button" onClick={() => setLocale("es")}>
      es
    </button>
  );
}

describe("LocaleProvider", () => {
  afterEach(() => {
    window.localStorage.clear();
    document.documentElement.lang = "";
  });

  it("sets <html lang> from the stored locale and follows changes", () => {
    render(
      <LocaleProvider>
        <SwitchToSpanish />
      </LocaleProvider>,
    );
    expect(document.documentElement.lang).toBe("en");

    act(() => screen.getByRole("button").click());

    expect(document.documentElement.lang).toBe("es");
  });

  it("starts from a stored Spanish locale", () => {
    window.localStorage.setItem("clarity.locale", "es");
    render(<LocaleProvider>{null}</LocaleProvider>);
    expect(document.documentElement.lang).toBe("es");
  });
});
