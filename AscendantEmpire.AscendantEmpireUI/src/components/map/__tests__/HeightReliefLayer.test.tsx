import { render, screen } from "@testing-library/react";

import HeightReliefLayer from "../HeightReliefLayer";

const ALTITUDES = [
  [3, 0],
  [1, -2],
];

describe("HeightReliefLayer", () => {
  it("draws the bands and cliffs of the map it is given", () => {
    render(<HeightReliefLayer altitudes={ALTITUDES} tileSizePx={50} />);

    const layer = screen.getByTestId("height-relief");

    expect(layer.querySelectorAll("[data-height-band]").length).toBeGreaterThan(0);
    expect(layer.querySelectorAll("[data-cliff]")).toHaveLength(2);
  });

  it("shows height numbers only when asked", () => {
    const { rerender } = render(<HeightReliefLayer altitudes={ALTITUDES} tileSizePx={50} />);

    expect(screen.queryByText("-2")).not.toBeInTheDocument();

    rerender(<HeightReliefLayer altitudes={ALTITUDES} tileSizePx={50} showNumbers />);

    expect(screen.getByText("-2")).toBeInTheDocument();
    expect(screen.getByText("3")).toBeInTheDocument();
  });

  it("never takes a pointer event from the tiles underneath", () => {
    render(<HeightReliefLayer altitudes={ALTITUDES} tileSizePx={50} />);

    expect(screen.getByTestId("height-relief")).toHaveStyle({ pointerEvents: "none" });
  });
});
