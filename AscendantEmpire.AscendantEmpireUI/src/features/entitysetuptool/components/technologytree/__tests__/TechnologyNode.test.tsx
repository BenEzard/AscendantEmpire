import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import { layOutTechnologyTree } from "../../../tools/technologyTreeLayout";
import TechnologyNode from "../TechnologyNode";
import { tech } from "./technologyFixtures";

// One box. Rendered inside an svg wrapper, because an SVG child outside one does not lay out or hit-test.
//
// Deliberately not tested: the hover appearance, which is pure CSS with no state behind it, and the exact pixel geometry, which the layout module owns.

/** A laid-out node for a technology, which is what the component takes. */
function nodeFor(technology = tech(1)) {
  return layOutTechnologyTree([technology]).nodesById.get(technology.id)!;
}

function renderNode(overrides: Partial<React.ComponentProps<typeof TechnologyNode>> = {}) {
  const onSelect = vi.fn();

  const { container } = render(
    <svg>
      <TechnologyNode node={nodeFor()} state="base" onSelect={onSelect} {...overrides} />
    </svg>,
  );

  return { onSelect, container };
}

// ─── What the box says ──────────────────────────────────────────────────────────

describe("the box", () => {
  it("carries the full display name and the edge counts as its tooltip, even when the label is truncated", () => {
    const longName = "Fundamentals of Military Service";

    const { container } = renderNode({ node: nodeFor(tech(1, { displayName: longName })) });

    // Queried directly rather than with getByTitle, which only matches a title element that is an immediate child of the svg — this one belongs to the
    // node's own group. The visible label is cut to fit the box; the title is where the whole name lives.
    expect(container.querySelector("title")?.textContent).toBe(`${longName} — 0 prerequisites, 0 dependents`);
  });

  it("no longer shows the technology's code, which the details panel and the outline carry instead", () => {
    renderNode();

    expect(screen.queryByText("T1")).not.toBeInTheDocument();
  });

  it("marks one dot per research bucket in use, and none for a bucket that is unused", () => {
    const { container } = render(
      <svg>
        <TechnologyNode node={nodeFor(tech(1, { directedRequired: 100, experienceRequired: 50, diffusionRequired: null }))} state="base" onSelect={vi.fn()} />
      </svg>,
    );

    expect(container.querySelector("[data-bucket='directed']")).not.toBeNull();
    expect(container.querySelector("[data-bucket='experience']")).not.toBeNull();
    expect(container.querySelector("[data-bucket='diffusion']")).toBeNull();
  });
});

// ─── Grant badges ───────────────────────────────────────────────────────────────

/** A run of badges, each labelled by its index, for the counts either side of the row's cap. */
function manyBadges(count: number) {
  return Array.from({ length: count }, (_, index) => ({ key: `k${index}`, kind: "unlock" as const, label: `Grant ${index}` }));
}

describe("grant badges", () => {
  it("draws one square per grant, each marked with its kind", () => {
    const { container } = renderNode({
      badges: [
        { key: "a", kind: "unlock", label: "Unlocks Timber" },
        { key: "b", kind: "sustenance", label: "Hunt +20% in Arid" },
      ],
    });

    expect(container.querySelectorAll("[data-grant-kind]")).toHaveLength(2);
    expect(container.querySelector("[data-grant-kind='sustenance']")).not.toBeNull();
  });

  it("gives each square the grant's own label as its tooltip", () => {
    const { container } = renderNode({ badges: [{ key: "a", kind: "sustenance", label: "Hunt +20% in Arid" }] });

    expect(container.querySelector("[data-grant-kind='sustenance'] title")?.textContent).toBe("Hunt +20% in Arid");
  });

  it("carries the kind's letter, so a square is never told apart by its colour alone", () => {
    const { container } = renderNode({ badges: [{ key: "a", kind: "extraction", label: "Bone extraction +95%" }] });

    // The letter's own text node, not the group's textContent — that would also sweep up the title and pass on the label's own characters.
    expect(container.querySelector("[data-grant-kind='extraction'] text")?.textContent).toBe("E");
  });

  it("sizes the letter for a twelve pixel square, which no Tailwind class can do here", () => {
    // The one attribute this node sets by hand rather than taking from a shared class. Tailwind v4 emits a utility only for a literal class
    // string, so the size travels as an inline style — and losing that line would leave every letter at the SVG default, spilling out of its
    // square across the whole canvas with nothing else failing.
    const { container } = renderNode({ badges: [{ key: "a", kind: "unlock", label: "Unlocks Timber" }] });

    expect(container.querySelector<SVGTextElement>("[data-grant-kind] text")?.style.fontSize).toBe("8px");
  });

  it("draws no squares for a technology that grants nothing", () => {
    const { container } = renderNode();

    expect(container.querySelectorAll("[data-grant-kind]")).toHaveLength(0);
  });

  it("caps the squares at six and names what it dropped", () => {
    const { container } = renderNode({ badges: manyBadges(9) });

    expect(container.querySelectorAll("[data-grant-kind]")).toHaveLength(6);

    const overflow = screen.getByTestId("technology-node-grant-overflow-1");

    // The marker's own text node, since the element's textContent also carries its title.
    expect(overflow.childNodes[overflow.childNodes.length - 1].textContent).toBe("+3");
    expect(overflow.querySelector("title")?.textContent).toBe("Grant 6, Grant 7, Grant 8");
  });

  it("shows no overflow marker at exactly six, the last count that fits", () => {
    const { container } = renderNode({ badges: manyBadges(6) });

    expect(container.querySelectorAll("[data-grant-kind]")).toHaveLength(6);
    expect(screen.queryByTestId("technology-node-grant-overflow-1")).not.toBeInTheDocument();
  });

  it("shows the marker at exactly seven, the first count that does not", () => {
    const { container } = renderNode({ badges: manyBadges(7) });

    expect(container.querySelectorAll("[data-grant-kind]")).toHaveLength(6);

    const overflow = screen.getByTestId("technology-node-grant-overflow-1");

    expect(overflow.childNodes[overflow.childNodes.length - 1].textContent).toBe("+1");
    expect(overflow.querySelector("title")?.textContent).toBe("Grant 6");
  });

  it("shows no overflow marker when every grant fits", () => {
    renderNode({ badges: [{ key: "a", kind: "unlock", label: "Unlocks Timber" }] });

    expect(screen.queryByTestId("technology-node-grant-overflow-1")).not.toBeInTheDocument();
  });
});

// ─── State ──────────────────────────────────────────────────────────────────────

describe("state", () => {
  it("reports the state it was given, so the canvas's highlighting is inspectable", () => {
    renderNode({ state: "prerequisite" });

    expect(screen.getByTestId("technology-node-1")).toHaveAttribute("data-state", "prerequisite");
  });

  it("marks the selected box with a corner notch, so selection is not carried by colour alone", () => {
    renderNode({ state: "selected" });

    expect(screen.getByTestId("technology-node-notch-1")).toBeInTheDocument();
  });

  it("gives an unselected box no notch", () => {
    renderNode({ state: "base" });

    expect(screen.queryByTestId("technology-node-notch-1")).not.toBeInTheDocument();
  });
});

// ─── Selection ──────────────────────────────────────────────────────────────────

describe("clicking", () => {
  it("reports the technology's id and holds no state of its own", async () => {
    const user = userEvent.setup();
    const { onSelect } = renderNode();

    await user.click(screen.getByTestId("technology-node-1"));

    expect(onSelect).toHaveBeenCalledWith(1);
  });
});
