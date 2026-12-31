import { fireEvent, render, screen } from "@testing-library/react";

import ToggleSwitch from "../ToggleSwitch";

const CASES = [true, false].flatMap((value) =>
  [true, false].flatMap((disabled) => (["switch", "label"] as const).map((target) => ({ value, disabled, target }))),
);

describe("ToggleSwitch", () => {
  it.each(CASES)("reports the opposite value once per click unless disabled: %o", ({ value, disabled, target }) => {
    const onChange = vi.fn();
    render(<ToggleSwitch id={7} value={value} onChange={onChange} label="Show heights" disabled={disabled} />);
    const toggle = screen.getByRole("switch", { name: "Show heights" });

    fireEvent.click(target === "switch" ? toggle : screen.getByText("Show heights"));

    expect(toggle).toHaveAttribute("aria-checked", String(value));
    expect(onChange.mock.calls).toEqual(disabled ? [] : [[7, !value]]);
  });
});
