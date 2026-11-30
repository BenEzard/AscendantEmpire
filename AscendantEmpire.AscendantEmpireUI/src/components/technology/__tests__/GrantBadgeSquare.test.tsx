import { render, screen } from "@testing-library/react";

import { GRANT_BADGE_SIZE } from "@/util/technologyGrantBadges";
import GrantBadgeSquare from "../GrantBadgeSquare";

// One square, drawn wherever a grant needs standing for: the tree legend's key at the tree's size, a research card at twice it.
//
// Deliberately not tested: the tint classes, which are Tailwind strings the kinds table owns, and the corner radius.

const CARD_SIZE = 24;

function squareIn(container: HTMLElement) {
  return container.querySelector("[data-grant-kind]")!;
}

describe("a grant badge square", () => {
  it("draws its kind's letter and marks the square with its kind", () => {
    const { container } = render(<GrantBadgeSquare kind="sustenance" size={CARD_SIZE} label="Hunt +20% in Arid" />);

    expect(squareIn(container)).not.toBeNull();
    expect(container.querySelector("[data-grant-kind='sustenance'] text")?.textContent).toBe("S");
  });

  it("takes the accessible name it is given, since the tooltip it sits in opens on hover alone", () => {
    render(<GrantBadgeSquare kind="unlock" size={CARD_SIZE} label="Unlocks Flint Axe" />);

    expect(screen.getByLabelText("Unlocks Flint Axe")).toBeInTheDocument();
  });

  it("sets the letter's font size inline, because Tailwind cannot emit a computed size class", () => {
    // Asserted as an inline style rather than a font-size attribute: a class-based or attribute-based size would leave the letter at the browser default
    // with nothing failing, which is the one way this component breaks silently.
    const { container } = render(<GrantBadgeSquare kind="extraction" size={CARD_SIZE} label="Bone extraction +95%" />);

    expect(container.querySelector<SVGTextElement>("text")?.style.fontSize).toBe("16px");
  });

  it("draws at the size it is given rather than at the tree's", () => {
    const { container } = render(<GrantBadgeSquare kind="obsolete" size={CARD_SIZE} label="Retires Digging Stick" />);

    const rect = container.querySelector("rect")!;

    expect(rect.getAttribute("width")).toBe(`${CARD_SIZE}`);
    expect(rect.getAttribute("height")).toBe(`${CARD_SIZE}`);
  });

  it("hides itself from the accessibility tree when something beside it already names the grant", () => {
    // The tree legend's key puts the description in visible text next to the square, so a labelled square would have a screen reader say it twice.
    const { container } = render(<GrantBadgeSquare kind="unlock" size={GRANT_BADGE_SIZE} label={null} />);

    expect(squareIn(container).getAttribute("aria-hidden")).toBe("true");
    expect(squareIn(container).getAttribute("role")).toBeNull();
  });

  it("draws the tree's own size when given it, so the legend's key cannot drift from the node's row", () => {
    const { container } = render(<GrantBadgeSquare kind="unlock" size={GRANT_BADGE_SIZE} label="Unlocks something" />);

    expect(container.querySelector("rect")?.getAttribute("width")).toBe(`${GRANT_BADGE_SIZE}`);
    expect(container.querySelector<SVGTextElement>("text")?.style.fontSize).toBe("8px");
  });
});
