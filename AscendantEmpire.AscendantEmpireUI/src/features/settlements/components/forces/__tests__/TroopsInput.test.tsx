import { useState } from "react";

import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import TroopsInput from "../TroopsInput";

/** Every multiple of `smallest` up to `largest`, as a commissioned unit's sizes are. */
function sizesUpTo(largest: number, smallest: number) {
  return Array.from({ length: Math.floor(largest / smallest) }, (_unused, index) => (index + 1) * smallest);
}

function renderInput(forceSizes: readonly number[], initialTroops = forceSizes[0] ?? 0) {
  const onKeyDown = vi.fn();

  function Harness() {
    const [troops, setTroops] = useState(initialTroops);

    return (
      <div onKeyDown={onKeyDown}>
        <TroopsInput forceSizes={forceSizes} troops={troops} onTroopsChange={setTroops} />
      </div>
    );
  }

  render(<Harness />);

  return { onKeyDown };
}

function textbox() {
  return screen.getByRole("textbox", { name: "Number of troops" });
}

function slider() {
  return screen.getByRole("slider", { name: "Troops" });
}

async function typeTroops(text: string) {
  await userEvent.clear(textbox());
  await userEvent.type(textbox(), text);
}

describe("TroopsInput", () => {
  /** The server refuses any other size. */
  it.each([
    { typed: "1100", shown: "1,100", why: "already legal" },
    { typed: "1,100", shown: "1,100", why: "typed with a separator" },
    { typed: "2000", shown: "1,991", why: "between two sizes" },
    { typed: "1", shown: "11", why: "below the smallest" },
    { typed: "99999", shown: "9,999", why: "above the largest" },
  ])("turns $typed into $shown, being $why", async ({ typed, shown }) => {
    renderInput(sizesUpTo(10_000, 11));

    await typeTroops(typed);
    await userEvent.tab();

    expect(textbox()).toHaveValue(shown);
  });

  /** Recruit can be pressed straight from the box, so a warning that waited for the number to apply would come too late. */
  it.each([
    { typed: "99999", warning: "Too many. The most you can recruit is 9,999." },
    { typed: "10000", warning: "Too many. The most you can recruit is 9,999." },
    { typed: "1", warning: "Too few. The fewest you can recruit is 11." },
    { typed: "2000", warning: "Sizes are multiples of 11, so this will be 1,991." },
    { typed: "abc", warning: "That is not a whole number, so the size stays at 1,100." },
    { typed: "1,991", warning: "" },
  ])("warns '$warning' for $typed, both while typing and once applied", async ({ typed, warning }) => {
    renderInput(sizesUpTo(10_000, 11), 1100);

    await typeTroops(typed);
    expect(screen.getByRole("status").textContent).toBe(warning);

    await userEvent.tab();
    expect(screen.getByRole("status").textContent).toBe(warning);
  });

  it("drops the warning once the slider picks a size", async () => {
    renderInput(sizesUpTo(10_000, 11));

    await typeTroops("99999");
    await userEvent.tab();
    fireEvent.change(slider(), { target: { value: "4" } });

    expect(screen.getByRole("status")).toBeEmptyDOMElement();
  });

  it("leaves the number alone while it is being typed, and applies it on Enter", async () => {
    renderInput(sizesUpTo(10_000, 11));

    await typeTroops("2000");
    expect(textbox()).toHaveValue("2000");

    await userEvent.keyboard("{Enter}");
    expect(textbox()).toHaveValue("1,991");
  });

  it.each(["{Backspace}", "abc", "-50", "1.5"])("puts the last value back when left holding %s", async (typed) => {
    renderInput(sizesUpTo(10_000, 11), 1100);

    await typeTroops(typed);
    await userEvent.tab();

    expect(textbox()).toHaveValue("1,100");
  });

  /** The dialog around it closes on Escape, which would lose the player's choices. */
  it("keeps Escape to itself only while there is typing to undo", async () => {
    const { onKeyDown } = renderInput(sizesUpTo(10_000, 11), 1100);

    await typeTroops("55");
    onKeyDown.mockClear();
    await userEvent.keyboard("{Escape}");
    expect(textbox()).toHaveValue("1,100");
    expect(onKeyDown).not.toHaveBeenCalled();

    await userEvent.keyboard("{Escape}");
    expect(onKeyDown).toHaveBeenCalledTimes(1);
  });

  it.each([
    { largest: 10_000, smallest: 11, end: "1,991" },
    { largest: 10_000, smallest: 10, end: "2,000" },
    { largest: 220, smallest: 10, end: "220" },
  ])("ends the slider at $end when sizes are multiples of $smallest up to $largest", ({ largest, smallest, end }) => {
    renderInput(sizesUpTo(largest, smallest));

    fireEvent.change(slider(), { target: { value: slider().getAttribute("max") } });

    expect(textbox()).toHaveValue(end);
  });

  it("rests the slider at its end above its range, without changing the number", async () => {
    renderInput(sizesUpTo(10_000, 10));

    await typeTroops("5000");
    await userEvent.tab();

    expect(textbox()).toHaveValue("5,000");
    expect(slider()).toHaveValue(slider().getAttribute("max"));
    expect(slider()).toHaveAttribute("aria-valuetext", "5,000 troops");
  });

  it.each([{ forceSizes: [] }, { forceSizes: [30] }])("cannot be changed when the sizes are $forceSizes", ({ forceSizes }) => {
    renderInput(forceSizes);

    expect(textbox()).toBeDisabled();
    expect(slider()).toBeDisabled();
  });
});
