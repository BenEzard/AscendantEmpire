import { fireEvent, render, screen } from "@testing-library/react";
import AssetIconImage from "../AssetIconImage";

const SMALL_PATH = "/resources/wood/pine-log_40px.png";
const LARGE_PATH = "/resources/wood/pine-log_120px.png";

describe("AssetIconImage", () => {
  it("draws the _120px sibling of the seeded path when the large variant is preferred", () => {
    render(<AssetIconImage iconPath={SMALL_PATH} size={120} preferLargeVariant alt="Pine Log" />);

    expect(screen.getByRole("img", { name: "Pine Log" })).toHaveAttribute("src", LARGE_PATH);
  });

  // The tickers render many icons at 40px, so the preference has to stay opt-in rather than become the component's default.
  it("draws the seeded path untouched when the large variant is not preferred", () => {
    render(<AssetIconImage iconPath={SMALL_PATH} alt="Pine Log" />);

    expect(screen.getByRole("img", { name: "Pine Log" })).toHaveAttribute("src", SMALL_PATH);
  });

  it("falls back to the seeded path when the large variant has not been drawn yet", () => {
    render(<AssetIconImage iconPath={SMALL_PATH} size={120} preferLargeVariant alt="Pine Log" />);

    fireEvent.error(screen.getByRole("img", { name: "Pine Log" }));

    expect(screen.getByRole("img", { name: "Pine Log" })).toHaveAttribute("src", SMALL_PATH);
  });

  // An SVG is already resolution-independent, so there is no sibling to look for and no 404 worth spending.
  it("leaves a path with no size suffix alone when the large variant is preferred", () => {
    render(<AssetIconImage iconPath="/resources/wood/pine-tree.svg" size={120} preferLargeVariant alt="Pine Tree" />);

    expect(screen.getByRole("img", { name: "Pine Tree" })).toHaveAttribute("src", "/resources/wood/pine-tree.svg");
  });

  it("falls back to the glyph once every candidate path has failed", () => {
    const { container } = render(<AssetIconImage iconPath={SMALL_PATH} size={120} preferLargeVariant alt="Pine Log" />);

    fireEvent.error(screen.getByRole("img", { name: "Pine Log" }));
    fireEvent.error(screen.getByRole("img", { name: "Pine Log" }));

    expect(container.querySelector("img")).not.toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Pine Log" }).querySelector("svg")).toBeInTheDocument();
  });

  it("holds the sized box without stretching art that is not square", () => {
    // None of the catalogue art is square — a _120px rock pile is 120x66 — so a box that sets both dimensions has to letterbox rather than fill.
    render(<AssetIconImage iconPath={SMALL_PATH} size={120} preferLargeVariant alt="Pine Log" />);

    expect(screen.getByRole("img", { name: "Pine Log" })).toHaveStyle({ width: "120px", height: "120px", objectFit: "contain" });
  });

  it("leaves an unsized icon's dimensions to the stylesheet", () => {
    // A ticker passes no size and lets AssetTicker.css drive the icon off --rt-size, which an inline width or height here would beat.
    render(<AssetIconImage iconPath={SMALL_PATH} alt="Pine Log" />);

    expect(screen.getByRole("img", { name: "Pine Log" })).not.toHaveAttribute("style");
  });

  it("falls back to the glyph when the catalogue row has no icon at all", () => {
    const { container } = render(<AssetIconImage iconPath="" size={40} alt="Pine Log" />);

    expect(container.querySelector("img")).not.toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Pine Log" }).querySelector("svg")).toBeInTheDocument();
  });
});
