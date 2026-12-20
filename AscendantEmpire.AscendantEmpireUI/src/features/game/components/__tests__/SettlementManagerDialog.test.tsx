import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import SettlementManagerDialog from "../SettlementManagerDialog";

// What is pinned here is the frame — the title, the pages the nav offers, and a large panel whose size does not move as the player pages through it. The
// Territory page's own drawing is covered by TerritoryGrid's tests.

vi.mock("@/features/settlements/components/territory/TerritoryPage", () => ({
  default: ({ settlementId }: { settlementId: number | null }) => <div data-testid="territory-page">{settlementId}</div>,
}));

vi.mock("@/features/settlements/components/buildings/BuildingsPage", () => ({
  default: ({ settlementId }: { settlementId: number | null }) => <div data-testid="buildings-page">{settlementId}</div>,
}));

function renderDialog(overrides: Partial<React.ComponentProps<typeof SettlementManagerDialog>> = {}) {
  const onClose = vi.fn();

  render(
    <QueryClientProvider client={new QueryClient()}>
      <SettlementManagerDialog
        show
        settlementName="Ravenhold"
        settlementTier="Village"
        settlementId={7}
        gameId={1}
        playerId={2}
        onClose={onClose}
        {...overrides}
      />
    </QueryClientProvider>,
  );

  return { onClose };
}

/** The content region PagedDialog pins when it is given a height — the icon-mode row holding the nav and the open page. */
function contentRegion(): HTMLElement {
  return document.querySelector<HTMLElement>('[class*="grid-cols-[auto_1fr]"]')!;
}

describe("SettlementManagerDialog", () => {
  it("titles itself with the settlement's tier and name", () => {
    renderDialog();

    expect(screen.getByText("Village: Ravenhold")).toBeInTheDocument();
  });

  /** The member name runs two words together, which the player should never read. */
  it("spells a multi-word tier out in the title", () => {
    renderDialog({ settlementTier: "MajorCity" });

    expect(screen.getByText("Major City: Ravenhold")).toBeInTheDocument();
  });

  /** Opened from a tile rather than a toolbar, so it may be mounted before any settlement has been double clicked. */
  it("falls back to its own name while it has no settlement", () => {
    renderDialog({ settlementName: null, settlementTier: null });

    expect(screen.getByText("Settlement Manager")).toBeInTheDocument();
  });

  it("stays closed when it is not shown", () => {
    renderDialog({ show: false });

    expect(screen.queryByText(/Ravenhold/)).not.toBeInTheDocument();
  });

  /** Every tab is an icon, so PagedDialog names each one by its label alone. */
  it("offers a page per section of the settlement, Garrison straight after Territory", () => {
    renderDialog();

    const tabNames = ["Overview", "Territory", "Garrison", "Population", "Production", "Buildings"];
    const tabs = tabNames.map((name) => screen.getByRole("button", { name }));

    for (let index = 1; index < tabs.length; index++) {
      expect(tabs[index - 1].compareDocumentPosition(tabs[index]) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    }
  });

  /** The nav only collapses to icon width when every page carries an icon, so one text tab would undo it. */
  it("labels every page with an icon rather than text", () => {
    renderDialog();

    for (const name of ["Overview", "Territory", "Garrison", "Population", "Production", "Buildings"]) {
      expect(screen.getByRole("button", { name }).querySelector("img")).toBeInTheDocument();
    }
  });

  it("shows the settlement's territory on the Territory page", async () => {
    renderDialog();

    await userEvent.click(screen.getByRole("button", { name: "Territory" }));

    expect(screen.getByTestId("territory-page")).toHaveTextContent("7");
  });

  it("shows the settlement's buildings on the Buildings page", async () => {
    renderDialog();

    await userEvent.click(screen.getByRole("button", { name: "Buildings" }));

    expect(screen.getByTestId("buildings-page")).toHaveTextContent("7");
  });

  it("heads every page with its name", async () => {
    renderDialog();

    for (const name of ["Overview", "Territory", "Garrison", "Population", "Production", "Buildings"]) {
      await userEvent.click(screen.getByRole("button", { name }));

      expect(screen.getByRole("heading", { level: 2, name })).toBeInTheDocument();
    }
  });

  it("opens on the Overview page", () => {
    renderDialog();

    expect(screen.getByRole("button", { name: "Overview" })).toHaveAttribute("aria-current", "page");
  });

  /** "Large" was the ask: the widest panel Modal offers. */
  it("takes the widest panel available", () => {
    renderDialog();

    expect(document.querySelector(".max-w-6xl")).toBeInTheDocument();
  });

  /** The other half of the ask: a page with more on it than another must not stretch the dialog, so the content region is pinned rather than sized to fit. */
  it("pins its content region to a fixed height", () => {
    renderDialog();

    expect(contentRegion().style.height).not.toBe("");
  });

  it("keeps that height when the player pages through it", async () => {
    renderDialog();

    const heightOnOpen = contentRegion().style.height;

    await userEvent.click(screen.getByRole("button", { name: "Buildings" }));

    expect(contentRegion().style.height).toBe(heightOnOpen);
  });

  /** Two ways out, which share an accessible name: the footer button and the panel's own ×. */
  it("closes on either of its close controls", async () => {
    const { onClose } = renderDialog();

    for (const control of screen.getAllByRole("button", { name: "Close" })) {
      await userEvent.click(control);
    }

    expect(onClose).toHaveBeenCalledTimes(2);
  });
});
