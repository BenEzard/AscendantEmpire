import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import MovementModePicker, { type MovementModePickerProps } from "../MovementModePicker";

function renderPicker(props: Partial<MovementModePickerProps> = {}) {
  const onChoose = vi.fn();
  const onClose = vi.fn();
  render(<MovementModePicker currentMode="Normal" onChoose={onChoose} onClose={onClose} {...props} />);

  return { onChoose, onClose };
}

const modeButton = (label: RegExp) => screen.getByRole("button", { name: label });

describe("MovementModePicker", () => {
  it("marks the current mode alone, and only closes when it is chosen again", async () => {
    const { onChoose, onClose } = renderPicker({ currentMode: "Unafraid" });

    expect(screen.getAllByRole("button", { pressed: true })).toEqual([modeButton(/^Unafraid/)]);

    await userEvent.click(modeButton(/^Unafraid/));

    expect(onChoose).not.toHaveBeenCalled();
    expect(onClose).toHaveBeenCalled();
  });

  it("marks nothing for forces in different modes, and lets any mode be chosen", async () => {
    const { onChoose } = renderPicker({ currentMode: null });

    expect(screen.queryByRole("button", { pressed: true })).not.toBeInTheDocument();

    await userEvent.click(modeButton(/^Forced March/));

    expect(onChoose).toHaveBeenCalledExactlyOnceWith("ForcedMarch");
  });

  it("disables Stealth alone when it is refused, giving the reason in place of the delay", () => {
    renderPicker({ stealthRefusal: "Too conspicuous.", isStealthDelayed: true });

    expect(screen.getAllByRole("button").filter((button) => button.hasAttribute("disabled"))).toEqual([modeButton(/^Stealth/)]);
    expect(modeButton(/^Stealth/)).toHaveTextContent("Too conspicuous.");
    expect(screen.queryByText(/until its next turn/)).not.toBeInTheDocument();
  });

  it.each([true, false])("warns that Stealth is delayed only when it is (%s), and still offers it", (isStealthDelayed) => {
    renderPicker({ isStealthDelayed });

    expect(modeButton(/^Stealth/)).toBeEnabled();
    expect(screen.queryByText(/until its next turn/) != null).toBe(isStealthDelayed);
  });

  it("closes on Escape and on a press outside, but leaves the toolbar's button to toggle it", async () => {
    render(
      <>
        <p>map</p>
        <div className="command-toolbox">toolbar</div>
      </>,
    );
    const { onClose } = renderPicker();

    await userEvent.click(screen.getByText("toolbar"));
    expect(onClose).not.toHaveBeenCalled();

    await userEvent.click(screen.getByText("map"));
    await userEvent.keyboard("{Escape}");
    expect(onClose).toHaveBeenCalledTimes(2);
  });
});
