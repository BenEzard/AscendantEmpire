import { render, screen } from "@testing-library/react";

import HeightNumbersLayer from "../HeightNumbersLayer";

describe("HeightNumbersLayer", () => {
  it("writes each tile's height on it", () => {
    render(
      <HeightNumbersLayer
        altitudes={[
          [3, 0],
          [1, -2],
        ]}
        tileSizePx={50}
      />,
    );

    expect([...screen.getByTestId("height-numbers").querySelectorAll("text")].map((text) => text.textContent)).toEqual(["3", "0", "1", "-2"]);
  });

  it("writes no number on a tile whose height is unknown", () => {
    render(<HeightNumbersLayer altitudes={[[1, null]]} tileSizePx={50} />);

    expect(screen.getByTestId("height-numbers").querySelectorAll("text")).toHaveLength(1);
  });

  it("never takes a pointer event from the tiles underneath", () => {
    render(<HeightNumbersLayer altitudes={[[1]]} tileSizePx={50} />);

    expect(screen.getByTestId("height-numbers")).toHaveStyle({ pointerEvents: "none" });
  });
});
