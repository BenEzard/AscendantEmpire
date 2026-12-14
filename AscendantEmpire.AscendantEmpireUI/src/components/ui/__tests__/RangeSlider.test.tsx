import { fireEvent, render, screen } from "@testing-library/react";
import { useState } from "react";
import RangeSlider from "../RangeSlider";

// The track is inset 46px at each end, so at this width one unit of a 0-100 track is one pixel.
const TRACK_INSET = 46;
const TRACK_WIDTH = 100 + TRACK_INSET * 2;

function Harness({ min, max, onChange, disabled }: { min: number; max: number; onChange: (next: object) => void; disabled?: boolean }) {
  const [range, setRange] = useState({ min, max });
  return (
    <RangeSlider
      label="Range"
      minValue={range.min}
      maxValue={range.max}
      trackMin={0}
      trackMax={100}
      disabled={disabled}
      onChange={(next) => {
        onChange(next);
        setRange(next);
      }}
    />
  );
}

const minKnob = () => screen.getByRole("slider", { name: "Range minimum" });
const maxKnob = () => screen.getByRole("slider", { name: "Range maximum" });
const track = () => minKnob().parentElement!;

const clickTrackAt = (value: number) => {
  const clientX = TRACK_INSET + value;
  fireEvent.pointerDown(track(), { clientX });
  fireEvent.pointerUp(track(), { clientX });
  fireEvent.click(track(), { clientX });
};

beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, "getBoundingClientRect").mockReturnValue(new DOMRect(0, 0, TRACK_WIDTH, 64));
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("RangeSlider track click", () => {
  it.each([
    { name: "the Min knob when it is nearer", start: [20, 80], click: 30, expected: { min: 30, max: 80 } },
    { name: "the Max knob when it is nearer", start: [20, 80], click: 70, expected: { min: 20, max: 70 } },
    { name: "the Min knob when both meet and the click is below them", start: [50, 50], click: 10, expected: { min: 10, max: 50 } },
    { name: "the Max knob when both meet and the click is above them", start: [50, 50], click: 90, expected: { min: 50, max: 90 } },
  ])("moves $name", ({ start, click, expected }) => {
    const onChange = vi.fn();
    render(<Harness min={start[0]} max={start[1]} onChange={onChange} />);

    clickTrackAt(click);

    expect(onChange).toHaveBeenCalledExactlyOnceWith(expected);
  });

  it("focuses the knob it moved, so the arrows can fine-tune it", () => {
    render(<Harness min={20} max={80} onChange={vi.fn()} />);

    clickTrackAt(70);

    expect(maxKnob()).toHaveFocus();
  });

  it("ignores a press that began on a knob, so ending a drag over the track moves nothing", () => {
    const onChange = vi.fn();
    render(<Harness min={50} max={50} onChange={onChange} />);
    minKnob().setPointerCapture = vi.fn();

    fireEvent.pointerDown(minKnob(), { clientX: TRACK_INSET + 50 });
    fireEvent.click(track(), { clientX: TRACK_INSET + 90 });

    expect(onChange).not.toHaveBeenCalled();
  });

  it("does nothing while disabled", () => {
    const onChange = vi.fn();
    render(<Harness min={20} max={80} onChange={onChange} disabled />);

    clickTrackAt(30);

    expect(onChange).not.toHaveBeenCalled();
  });
});

describe("RangeSlider paging keys", () => {
  it("moves a knob by a tenth of the track", () => {
    const onChange = vi.fn();
    render(<Harness min={20} max={80} onChange={onChange} />);

    fireEvent.keyDown(minKnob(), { key: "PageUp" });
    expect(onChange).toHaveBeenLastCalledWith({ min: 30, max: 80 });

    fireEvent.keyDown(maxKnob(), { key: "PageDown" });
    expect(onChange).toHaveBeenLastCalledWith({ min: 30, max: 70 });
  });

  it("stops a paged knob at the other one", () => {
    const onChange = vi.fn();
    render(<Harness min={75} max={80} onChange={onChange} />);

    fireEvent.keyDown(minKnob(), { key: "PageUp" });

    expect(onChange).toHaveBeenLastCalledWith({ min: 80, max: 80 });
  });
});
