import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import type { ForceOrganisation } from "@/features/settlements/components/forces/forceOrganisation";
import { toUnlockedUnitTemplates } from "@/features/settlements/components/forces/unitTemplates";
import { templateSummary } from "@/features/settlements/components/forces/__tests__/unitTemplateFixtures";

import SplitFormationsDialog, { type DivisibleUnit } from "../SplitFormationsDialog";
import type { BattlePiece } from "../splitFormationsModel";
import { fieldUnit } from "./splitFormationsFixtures";

const { splitFormations, setBattleGroups } = vi.hoisted(() => ({ splitFormations: vi.fn(), setBattleGroups: vi.fn() }));

vi.mock("@/features/game/api/playerBattleMapApi", () => ({ setBattleGroups }));
vi.mock("@/features/game/api/splitForceApi", () => ({ splitFormations, splitForce: vi.fn(), getSplitForceOptions: vi.fn() }));

const [INFANTRY_TEMPLATE] = toUnlockedUnitTemplates([templateSummary(10, "Infantry")]);
const [SETTLER_TEMPLATE] = toUnlockedUnitTemplates([templateSummary(20, "Settler")]);
const INFANTRY: ForceOrganisation = {
  kind: "commissioned",
  movementDomain: "Land",
  tiers: [
    { name: "Company", namePlural: "Companies", multiplier: 10, size: 10 },
    { name: "Platoon", namePlural: "Platoons", multiplier: 5, size: 50 },
  ],
  rankTitles: ["Lieutenant", "Captain", "Major"],
};
const SETTLERS: ForceOrganisation = { kind: "unled", baseSize: 25, defaultSize: 200, maximumSize: 200 };

const PLATOON: DivisibleUnit = { unit: fieldUnit({ id: 1 }), template: INFANTRY_TEMPLATE, organisation: INFANTRY };
const SETTLER_UNIT: DivisibleUnit = { unit: fieldUnit({ id: 2 }), template: SETTLER_TEMPLATE, organisation: SETTLERS };

function renderDialog(units: readonly DivisibleUnit[] = [PLATOON, SETTLER_UNIT], battlePieces?: readonly BattlePiece[]) {
  const queryClient = new QueryClient({ defaultOptions: { mutations: { retry: false } } });
  const onClose = vi.fn();
  const onSplit = vi.fn();

  render(
    <QueryClientProvider client={queryClient}>
      <SplitFormationsDialog units={units} battlePieces={battlePieces} gameId={1} playerId={1} onClose={onClose} onSplit={onSplit} />
    </QueryClientProvider>,
  );

  return { user: userEvent.setup(), onClose, onSplit };
}

/** The trees on show, left to right, one for each resulting Force. */
function trees() {
  return screen.getAllByRole("group", { name: /^Force \d+$/ });
}

/** The first line above a card with this name, in the given tree. */
function cutLine(tree: HTMLElement, name: string) {
  return within(tree).getAllByRole("button", { name: `Cut out ${name}` })[0];
}

/** Drags the first card with this name from one tree onto another. */
function drag(source: HTMLElement, name: string, target: HTMLElement) {
  const card = within(source).getAllByText(name)[0].closest('[draggable="true"]')!;
  // jsdom has no DataTransfer.
  const dataTransfer = { setData: vi.fn(), effectAllowed: "" };

  fireEvent.dragStart(card, { dataTransfer });
  fireEvent.dragOver(target, { dataTransfer });
  fireEvent.drop(target, { dataTransfer });
}

describe("SplitFormationsDialog", () => {
  beforeEach(() => {
    splitFormations.mockReset();
    splitFormations.mockResolvedValue(undefined);
  });

  it("opens on the Force as one tree, with nothing yet to split", () => {
    renderDialog();

    expect(trees()).toHaveLength(1);
    expect(within(trees()[0]).getByText("Command")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Split" })).toBeDisabled();
  });

  it.each(["Infantry Platoon", "Company", "Settler group"])("cuts out a %s as a Force of its own", async (name) => {
    const { user } = renderDialog();

    await user.click(cutLine(trees()[0], name));

    expect(trees()).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeEnabled();
  });

  it("moves a formation dragged onto another tree, and rejoins it when it is dragged back", async () => {
    const { user } = renderDialog();

    await user.click(cutLine(trees()[0], "Settler"));
    drag(trees()[0], "Company", trees()[1]);

    expect(within(trees()[0]).getAllByText("Company")).toHaveLength(4);
    expect(within(trees()[1]).getByText("Infantry Company")).toBeInTheDocument();

    drag(trees()[1], "Infantry Company", trees()[0]);

    expect(within(trees()[0]).getAllByText("Company")).toHaveLength(5);
    expect(within(trees()[1]).queryByText("Infantry Company")).not.toBeInTheDocument();
  });

  it("removes a tree when its last piece is dragged out", async () => {
    const { user } = renderDialog();

    await user.click(cutLine(trees()[0], "Settler"));
    drag(trees()[1], "Settler", trees()[0]);

    expect(trees()).toHaveLength(1);
  });

  it("joins two trees with the plus between them", async () => {
    const { user } = renderDialog();

    await user.click(cutLine(trees()[0], "Company"));
    await user.click(screen.getByRole("button", { name: "Join force 1 and force 2" }));

    expect(trees()).toHaveLength(1);
    expect(within(trees()[0]).getAllByText("Company")).toHaveLength(5);
  });

  it("sends every unit and the division as composed", async () => {
    const { user, onSplit, onClose } = renderDialog();

    await user.click(cutLine(trees()[0], "Company"));
    await user.click(screen.getByRole("button", { name: "Split into 2 forces" }));

    await waitFor(() => expect(onSplit).toHaveBeenCalledWith("Force split into 2 forces."));
    expect(onClose).toHaveBeenCalledOnce();
    expect(splitFormations).toHaveBeenCalledWith({
      unitInstanceIds: [1, 2],
      groups: [
        {
          pieces: [
            { unitInstanceId: 1, size: 40, keepsOriginal: true },
            { unitInstanceId: 2, size: 50, keepsOriginal: true },
          ],
        },
        { pieces: [{ unitInstanceId: 1, size: 10, keepsOriginal: false }] },
      ],
    });
  });

  it("divides an unled unit by the troops it has left, not the strength it was recruited at", async () => {
    const { user } = renderDialog([PLATOON, { ...SETTLER_UNIT, unit: fieldUnit({ id: 2, initialStrength: 200, healthyTroops: 150 }) }]);

    await user.click(cutLine(trees()[0], "Settler group"));
    await user.click(screen.getByRole("button", { name: "Split into 2 forces" }));

    await waitFor(() => expect(splitFormations).toHaveBeenCalledOnce());
    expect(splitFormations.mock.calls[0][0].groups).toEqual([
      {
        pieces: [
          { unitInstanceId: 1, size: 50, keepsOriginal: true },
          { unitInstanceId: 2, size: 125, keepsOriginal: true },
        ],
      },
      { pieces: [{ unitInstanceId: 2, size: 25, keepsOriginal: false }] },
    ]);
  });

  it("shows what each piece has left, and will not leave one with no troops", async () => {
    const mauled: DivisibleUnit = { ...PLATOON, unit: fieldUnit({ id: 1, healthyTroops: 1, injuredTroops: 1 }) };
    const { user } = renderDialog([mauled]);

    expect(within(trees()[0]).getByText("2 (1 wounded)")).toBeInTheDocument();

    await user.click(cutLine(trees()[0], "Company"));

    expect(screen.getByText("Too few of Infantry's troops are left to divide it that way.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeDisabled();
  });

  /** Closing then would hide a refusal. */
  it("stays open while the split is being sent", async () => {
    splitFormations.mockReturnValue(new Promise(() => {}));
    const { user, onClose } = renderDialog();

    await user.click(cutLine(trees()[0], "Company"));
    await user.click(screen.getByRole("button", { name: "Split into 2 forces" }));
    await user.keyboard("{Escape}");
    await user.click(screen.getByRole("button", { name: "Close" }));

    expect(onClose).not.toHaveBeenCalled();
  });

  it("shows a refusal in the server's own words", async () => {
    splitFormations.mockRejectedValue(new Error("Infantry is in battle."));
    const { user, onSplit } = renderDialog();

    await user.click(cutLine(trees()[0], "Company"));
    await user.click(screen.getByRole("button", { name: "Split into 2 forces" }));

    expect(await screen.findByText("Infantry is in battle.")).toBeInTheDocument();
    expect(onSplit).not.toHaveBeenCalled();
  });

  describe("for a battle", () => {
    beforeEach(() => {
      setBattleGroups.mockReset();
      setBattleGroups.mockResolvedValue(undefined);
    });

    it("cuts a formation out of a unit, but never divides an unled one", async () => {
      const { user, onClose } = renderDialog(undefined, [
        { unitInstanceId: 1, size: 50, battleGroupNumber: null },
        { unitInstanceId: 2, size: 50, battleGroupNumber: null },
      ]);

      expect(within(trees()[0]).getAllByRole("button", { name: "Cut out Settler" })).toHaveLength(1);
      expect(within(trees()[0]).queryByRole("button", { name: "Cut out Settler group" })).not.toBeInTheDocument();

      await user.click(cutLine(trees()[0], "Company"));
      await user.click(screen.getByRole("button", { name: "Split into 2 forces" }));

      await waitFor(() => expect(onClose).toHaveBeenCalledOnce());
      expect(setBattleGroups).toHaveBeenCalledWith([
        {
          pieces: [
            { unitInstanceId: 1, size: 40 },
            { unitInstanceId: 2, size: 50 },
          ],
        },
        { pieces: [{ unitInstanceId: 1, size: 10 }] },
      ]);
      expect(splitFormations).not.toHaveBeenCalled();
    });

    it("moves an unled unit whole at the size it was recruited at, whatever it has left", async () => {
      const { user } = renderDialog(
        [PLATOON, { ...SETTLER_UNIT, unit: fieldUnit({ id: 2, initialStrength: 200, healthyTroops: 150 }) }],
        [
          { unitInstanceId: 1, size: 50, battleGroupNumber: null },
          { unitInstanceId: 2, size: 200, battleGroupNumber: null },
        ],
      );

      await user.click(cutLine(trees()[0], "Settler"));
      await user.click(screen.getByRole("button", { name: "Split into 2 forces" }));

      await waitFor(() =>
        expect(setBattleGroups).toHaveBeenCalledWith([{ pieces: [{ unitInstanceId: 1, size: 50 }] }, { pieces: [{ unitInstanceId: 2, size: 200 }] }]),
      );
    });

    it("opens on the groups the Command is already in, and can put it back together", async () => {
      const { user } = renderDialog(undefined, [
        { unitInstanceId: 1, size: 50, battleGroupNumber: null },
        { unitInstanceId: 2, size: 50, battleGroupNumber: 1 },
      ]);

      expect(trees()).toHaveLength(2);
      expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeDisabled();

      await user.click(screen.getByRole("button", { name: "Join force 1 and force 2" }));
      await user.click(screen.getByRole("button", { name: "Keep together" }));

      await waitFor(() =>
        expect(setBattleGroups).toHaveBeenCalledWith([
          {
            pieces: [
              { unitInstanceId: 1, size: 50 },
              { unitInstanceId: 2, size: 50 },
            ],
          },
        ]),
      );
    });
  });
});
