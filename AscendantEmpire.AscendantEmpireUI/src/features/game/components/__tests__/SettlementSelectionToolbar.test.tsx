import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ObservedStructureTile } from "@/features/map/components/TileTypes";
import SettlementSelectionToolbar from "../SettlementSelectionToolbar";

function settlement(overrides: Partial<ObservedStructureTile> = {}): ObservedStructureTile {
  return { id: 7, structureId: 1, structureCode: "village", settlementName: "Ravenhold", settlementTier: "Village", settlementId: 1, positionOnTile: 1, completionPercent: 100, ...overrides };
}

describe("SettlementSelectionToolbar", () => {
  it("renders nothing without a settlement", () => {
    render(<SettlementSelectionToolbar settlement={null} canOpen onOpen={() => {}} />);

    expect(screen.queryByLabelText("Settlement selection toolbar")).not.toBeInTheDocument();
  });

  /** A watchtower or totem pole is a structure but nobody's settlement, so the bar has nothing to show for it. */
  it("renders nothing for a structure that is not a settlement", () => {
    render(<SettlementSelectionToolbar settlement={settlement({ settlementName: null })} canOpen onOpen={() => {}} />);

    expect(screen.queryByLabelText("Settlement selection toolbar")).not.toBeInTheDocument();
  });

  it("draws the settlement's art with its name beneath", () => {
    const { container } = render(<SettlementSelectionToolbar settlement={settlement()} canOpen onOpen={() => {}} />);

    expect(container.querySelector(".observed-structure__image")).toBeInTheDocument();
    expect(container.querySelector(".settlement-selection-toolbar__name")?.textContent).toBe("Ravenhold");
  });

  it("opens the player's own settlement when its button is pressed", async () => {
    const onOpen = vi.fn();
    const ravenhold = settlement();
    render(<SettlementSelectionToolbar settlement={ravenhold} canOpen onOpen={onOpen} />);

    await userEvent.click(screen.getByRole("button", { name: "Open Ravenhold" }));

    expect(onOpen).toHaveBeenCalledWith(ravenhold);
  });

  /** A rival's settlement is shown for what it is but offers nothing to press, since the manager is only for the player's own. */
  it("shows a settlement the player cannot open without a button", () => {
    render(<SettlementSelectionToolbar settlement={settlement()} canOpen={false} onOpen={() => {}} />);

    expect(screen.queryByRole("button")).not.toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Ravenhold" })).toBeInTheDocument();
  });

  /** Rounded down so a site never reads as finished before it is, with the map's completion bar kept alongside. */
  it("shows how far along a settlement still being built is", () => {
    const { container } = render(<SettlementSelectionToolbar settlement={settlement({ completionPercent: 99.9 })} canOpen={false} onOpen={() => {}} />);

    expect(screen.getByText("Building 99%")).toBeInTheDocument();
    expect(screen.getByRole("img", { name: "Ravenhold, building 99%" })).toBeInTheDocument();
    expect(container.querySelector(".observed-structure__completion-bar")).toBeInTheDocument();
  });

  it("shows no progress for a finished settlement", () => {
    render(<SettlementSelectionToolbar settlement={settlement()} canOpen onOpen={() => {}} />);

    expect(screen.queryByText(/Building/)).not.toBeInTheDocument();
  });
});
