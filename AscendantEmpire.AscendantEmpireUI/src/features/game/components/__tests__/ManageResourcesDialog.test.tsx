import { fireEvent, render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import ManageResourcesDialog from "../ManageResourcesDialog";
import type { AssetStack, TakeResourcesForce, TileAssetStack } from "../takeResourcesCargo";

// Both weigh one, so every capacity figure below reads as a count of units and the cases stay about the dialog rather than the arithmetic.
const BERRIES: AssetStack = { assetId: 1, displayName: "Berries", iconPath: "", quantity: 0, carryingWeight: 1 };
const FISH: AssetStack = { assetId: 2, displayName: "Fish", iconPath: "", quantity: 0, carryingWeight: 1 };

const TILE_ASSETS: TileAssetStack[] = [
  { ...BERRIES, quantity: 7000, isEstimate: true },
  { ...FISH, quantity: 40, isEstimate: false },
];

function force(overrides: Partial<TakeResourcesForce> = {}): TakeResourcesForce {
  return {
    forceId: 1,
    displayName: "Spearmen",
    imageSrc: undefined,
    healthyIndividuals: 40,
    injuredIndividuals: 0,
    initialStrength: 40,
    movementRemaining: 3,
    movementPoints: 3,
    turnRemaining: 1,
    capacity: 200,
    capacityPerIndividual: 5,
    carrying: [],
    ...overrides,
  };
}

function renderDialog(forces: TakeResourcesForce[], onConfirm = vi.fn()) {
  render(<ManageResourcesDialog show tileAssets={TILE_ASSETS} forces={forces} onClose={vi.fn()} onConfirm={onConfirm} />);

  return onConfirm;
}

function drag(asset: HTMLElement, target: HTMLElement) {
  fireEvent.dragStart(asset);
  fireEvent.dragOver(target);
  fireEvent.drop(target);
  fireEvent.dragEnd(asset);
}

const availablePanel = () => screen.getByRole("group", { name: "Available" });
const forcePanel = (name: string) => screen.getByRole("group", { name });

describe("ManageResourcesDialog", () => {
  it("shows the tile's Assets with estimates marked", () => {
    renderDialog([force()]);

    expect(within(availablePanel()).getByText("~7000")).toBeInTheDocument();
    expect(within(availablePanel()).getByText("40")).toBeInTheDocument();
    expect(screen.getByText("Drop")).toBeInTheDocument();
  });

  it("draws each Force's health above it, split into healthy, injured and lost", () => {
    renderDialog([force({ healthyIndividuals: 20, injuredIndividuals: 10, initialStrength: 40 })]);

    const panel = forcePanel("Spearmen");

    expect(panel.querySelector(".observed-force__health-fill--healthy")).toHaveStyle({ width: "50%" });
    expect(panel.querySelector(".observed-force__health-fill--injured")).toHaveStyle({ width: "25%" });
    expect(panel.querySelector(".observed-force__health-fill--dead")).toHaveStyle({ width: "25%" });
  });

  it("reads out each Force's health and movement beside it", () => {
    renderDialog([force({ healthyIndividuals: 20, injuredIndividuals: 10, movementRemaining: 1.5, movementPoints: 3 })]);

    expect(within(forcePanel("Spearmen")).getByText("Troops: 20 / 10")).toBeInTheDocument();
    expect(within(forcePanel("Spearmen")).getByText("Movement: 1.5 / 3")).toBeInTheDocument();
  });

  it("loads a Force with as much as it can carry and lowers what is available", () => {
    renderDialog([force()]);

    drag(within(availablePanel()).getByLabelText("Berries"), forcePanel("Spearmen"));

    expect(screen.getByLabelText("Berries carried by Spearmen")).toHaveValue(200);
    expect(within(availablePanel()).getByText("~6800")).toBeInTheDocument();
    expect(within(forcePanel("Spearmen")).getByText("Uses its turn")).toBeInTheDocument();
  });

  it("returns cargo dragged onto Drop to the available Assets", () => {
    renderDialog([force({ carrying: [{ ...FISH, quantity: 10 }] })]);

    drag(within(forcePanel("Spearmen")).getByLabelText("Fish"), screen.getByTestId("drop-zone"));

    expect(within(availablePanel()).getByText("50")).toBeInTheDocument();
    expect(screen.queryByLabelText("Fish carried by Spearmen")).not.toBeInTheDocument();
  });

  it("treats a drop anywhere on the Available panel as a Drop", () => {
    renderDialog([force({ carrying: [{ ...FISH, quantity: 10 }] })]);

    drag(within(forcePanel("Spearmen")).getByLabelText("Fish"), availablePanel());

    expect(within(availablePanel()).getByText("50")).toBeInTheDocument();
  });

  /** The server banks a drop on the player's own settlement territory, so the target says where the goods are really going. */
  it("labels the drop target Deposit when a drop here goes into the player's settlement", () => {
    render(<ManageResourcesDialog show tileAssets={TILE_ASSETS} forces={[force()]} dropsIntoSettlement onClose={vi.fn()} onConfirm={vi.fn()} />);

    expect(screen.getByTestId("drop-zone")).toHaveTextContent("Deposit");
    expect(screen.queryByText("Drop")).not.toBeInTheDocument();
  });

  /** Destroying is not built yet, so its target is shown beside Drop but says it is unavailable. */
  it("shows Drop and a disabled Destroy side by side", () => {
    renderDialog([force()]);

    const drop = screen.getByTestId("drop-zone");
    const destroy = screen.getByTestId("destroy-zone");

    expect(drop).toHaveTextContent("Drop");
    expect(destroy).toHaveTextContent("Destroy");
    expect(destroy).toHaveAttribute("aria-disabled", "true");
    expect(drop.parentElement).toBe(destroy.parentElement);
  });

  /** Destroy sits inside the Available panel, so a drag released on it must not fall through to the panel's own Drop. */
  it("leaves a Force's cargo where it was when dragged onto Destroy", () => {
    renderDialog([force({ carrying: [{ ...FISH, quantity: 10 }] })]);

    drag(within(forcePanel("Spearmen")).getByLabelText("Fish"), screen.getByTestId("destroy-zone"));

    expect(screen.getByLabelText("Fish carried by Spearmen")).toHaveValue(10);
    expect(within(availablePanel()).getByText("40")).toBeInTheDocument();
  });

  it("moves cargo between Forces", () => {
    renderDialog([force({ carrying: [{ ...FISH, quantity: 10 }] }), force({ forceId: 2, displayName: "Bowmen" })]);

    drag(within(forcePanel("Spearmen")).getByLabelText("Fish"), forcePanel("Bowmen"));

    expect(screen.getByLabelText("Fish carried by Bowmen")).toHaveValue(10);
    expect(screen.queryByLabelText("Fish carried by Spearmen")).not.toBeInTheDocument();
  });

  it("puts back the difference when a carried quantity is lowered", async () => {
    renderDialog([force()]);
    drag(within(availablePanel()).getByLabelText("Berries"), forcePanel("Spearmen"));

    const field = screen.getByLabelText("Berries carried by Spearmen");
    await userEvent.clear(field);
    await userEvent.type(field, "150{Enter}");

    expect(field).toHaveValue(150);
    expect(within(availablePanel()).getByText("~6850")).toBeInTheDocument();
  });

  it("will not raise a carried quantity", async () => {
    renderDialog([force({ carrying: [{ ...FISH, quantity: 10 }] })]);

    const field = screen.getByLabelText("Fish carried by Spearmen");
    await userEvent.clear(field);
    await userEvent.type(field, "99{Enter}");

    expect(field).toHaveValue(10);
  });

  it("greys out a Force with no turn left and offers it no slot to load", () => {
    renderDialog([force({ turnRemaining: 0 })]);

    expect(forcePanel("Spearmen")).toHaveClass("grayscale");
    expect(within(forcePanel("Spearmen")).getByText("No turns remaining")).toBeInTheDocument();
    expect(screen.queryByTestId("cargo-placeholder")).not.toBeInTheDocument();

    drag(within(availablePanel()).getByLabelText("Berries"), forcePanel("Spearmen"));

    expect(screen.queryByLabelText("Berries carried by Spearmen")).not.toBeInTheDocument();
  });

  it("offers a slot to load only while the Force has room, and says it is at carrying capacity instead", () => {
    renderDialog([force({ capacity: 10, carrying: [{ ...FISH, quantity: 10 }] })]);

    expect(screen.queryByTestId("cargo-placeholder")).not.toBeInTheDocument();
    expect(within(forcePanel("Spearmen")).getByText("At carrying capacity")).toBeInTheDocument();
  });

  /** A Force whose design was compiled before Carrying Capacities existed reads as zero, and an empty grid alone would look like a broken dialog. */
  it("says so when a Force has no carrying capacity at all", () => {
    renderDialog([force({ capacity: 0 })]);

    expect(within(forcePanel("Spearmen")).getByText("No carrying capacity")).toBeInTheDocument();
    expect(screen.queryByTestId("cargo-placeholder")).not.toBeInTheDocument();
  });

  /** Priced per individual rather than divided out of the capacity, which reads as zero for a Force of nothing but wounded. */
  it("explains what the wounded cost the capacity, and says nothing when there are none", async () => {
    renderDialog([force({ healthyIndividuals: 30, injuredIndividuals: 10, capacity: 150, capacityPerIndividual: 5 })]);

    await userEvent.hover(within(forcePanel("Spearmen")).getByText("0 / 150"));

    expect(screen.getByRole("tooltip")).toHaveTextContent("-50 carrying capacity due to injured");
  });

  it("leaves the capacity figure untooltipped for a Force at full strength", async () => {
    renderDialog([force({ injuredIndividuals: 0 })]);

    await userEvent.hover(within(forcePanel("Spearmen")).getByText("0 / 200"));

    expect(screen.queryByRole("tooltip")).not.toBeInTheDocument();
  });

  it("explains a capacity of nothing for a Force with no healthy individuals left", async () => {
    renderDialog([force({ healthyIndividuals: 0, injuredIndividuals: 40, capacity: 0, capacityPerIndividual: 5 })]);

    await userEvent.hover(within(forcePanel("Spearmen")).getByText("0 / 0"));

    expect(screen.getByRole("tooltip")).toHaveTextContent("-200 carrying capacity due to injured");
  });

  /** A server that predates the per-individual figure omits it, and a tooltip reading "-NaN" is worse than none. */
  it("says nothing rather than NaN when the per-individual capacity is missing", async () => {
    renderDialog([force({ injuredIndividuals: 10, capacityPerIndividual: undefined as unknown as number })]);

    await userEvent.hover(within(forcePanel("Spearmen")).getByText("0 / 200"));

    expect(screen.queryByRole("tooltip")).not.toBeInTheDocument();
  });

  it("drags from anywhere on an Asset's tile, not just its icon", () => {
    renderDialog([force()]);

    const tile = within(availablePanel()).getByLabelText("Fish");

    expect(tile).toHaveAttribute("draggable", "true");
    expect(tile).toHaveTextContent("40");
  });

  it("puts everything back as it was when the dialog opened on Reset", async () => {
    renderDialog([force({ carrying: [{ ...FISH, quantity: 10 }] })]);
    const reset = screen.getByRole("button", { name: "Reset" });

    expect(reset).toBeDisabled();

    drag(within(availablePanel()).getByLabelText("Berries"), forcePanel("Spearmen"));
    await userEvent.click(reset);

    expect(screen.queryByLabelText("Berries carried by Spearmen")).not.toBeInTheDocument();
    expect(screen.getByLabelText("Fish carried by Spearmen")).toHaveValue(10);
    expect(within(availablePanel()).getByText("~7000")).toBeInTheDocument();
    expect(reset).toBeDisabled();
  });

  it("enables Confirm once something moves and hands back the plan", async () => {
    const onConfirm = renderDialog([force()]);
    const confirm = screen.getByRole("button", { name: "Confirm" });

    expect(confirm).toBeDisabled();

    drag(within(availablePanel()).getByLabelText("Fish"), forcePanel("Spearmen"));
    await userEvent.click(confirm);

    expect(onConfirm).toHaveBeenCalledWith({
      available: [{ ...BERRIES, quantity: 7000, isEstimate: true }],
      forces: [{ forceId: 1, carrying: [{ ...FISH, quantity: 40 }], spendsTurn: true }],
    });
  });
});
