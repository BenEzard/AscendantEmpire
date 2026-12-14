import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import AssetSliderCollection from "@/features/game/assets/slider/AssetSliderCollection";
import Slider, { type LockedState } from "../Slider";
import { rebalance, type CollectionState } from "../SliderCollectionContext";

const thumb = (name: string) => screen.getByRole("slider", { name }) as HTMLInputElement;

describe("Slider", () => {
  it("exposes its name, bounds, value and formatted value", () => {
    render(<Slider id={1} code="food" label="Food" initialValue={40} formatLabel={(value) => `${value}%`} />);

    expect(thumb("Food")).toHaveAttribute("min", "0");
    expect(thumb("Food")).toHaveAttribute("max", "100");
    expect(thumb("Food")).toHaveValue("40");
    expect(thumb("Food")).toHaveAttribute("aria-valuetext", "40%");
  });

  it("is a tab stop", async () => {
    render(<Slider id={1} code="food" label="Food" />);

    await userEvent.setup().tab();

    expect(thumb("Food")).toHaveFocus();
  });

  it("reports a change when used outside a collection", () => {
    const onChange = vi.fn();
    render(<Slider id={1} code="food" label="Food" initialValue={40} onChange={onChange} />);

    fireEvent.change(thumb("Food"), { target: { value: "41" } });

    expect(onChange).toHaveBeenCalledExactlyOnceWith(41);
    expect(thumb("Food")).toHaveValue("41");
  });

  it.each<LockedState>(["locked", "systemlocked", "systemlockedinvisible"])("cannot be moved while %s", (lockedState) => {
    render(<Slider id={1} code="food" label="Food" lockedState={lockedState} />);

    expect(thumb("Food")).toBeDisabled();
  });

  it("goes through the collection, so the other sliders make room", () => {
    render(
      <AssetSliderCollection assetsAddedPerTurn={1000}>
        <Slider id={1} code="food" label="Food" initialValue={50} />
        <Slider id={2} code="wood" label="Wood" initialValue={50} />
      </AssetSliderCollection>,
    );

    fireEvent.change(thumb("Food"), { target: { value: "80" } });

    expect(thumb("Food")).toHaveValue("80");
    expect(thumb("Wood")).toHaveValue("20");
  });

  it("stops at the room the locked sliders leave", () => {
    render(
      <AssetSliderCollection assetsAddedPerTurn={1000}>
        <Slider id={1} code="food" label="Food" initialValue={30} />
        <Slider id={2} code="wood" label="Wood" initialValue={60} lockedState="locked" />
      </AssetSliderCollection>,
    );

    fireEvent.change(thumb("Food"), { target: { value: "90" } });

    expect(thumb("Food")).toHaveValue("40");
    expect(thumb("Wood")).toHaveValue("60");
  });

  it("names the lock button after its slider", async () => {
    render(<Slider id={1} code="food" label="Food" />);

    await userEvent.setup().click(screen.getByRole("button", { name: "Lock Food" }));

    expect(screen.getByRole("button", { name: "Unlock Food" })).toBeInTheDocument();
    expect(thumb("Food")).toBeDisabled();
  });

  it("does not offer to unlock a permanently locked slider", () => {
    render(<Slider id={1} code="food" label="Food" lockedState="systemlocked" />);

    expect(screen.getByRole("button", { name: "Food permanently locked" })).toBeInTheDocument();
  });
});

describe("rebalance", () => {
  it("does not count an unlockable slider's own value against it", () => {
    const state: CollectionState = {
      order: ["a", "b"],
      entries: {
        a: { numericId: 1, code: "a", value: 60, lockState: "unlockable" },
        b: { numericId: 2, code: "b", value: 40, lockState: "unlocked" },
      },
    };

    const next = rebalance(state, "a", 61);

    expect(next.entries.a.value).toBe(61);
    expect(next.entries.b.value).toBe(39);
  });
});
