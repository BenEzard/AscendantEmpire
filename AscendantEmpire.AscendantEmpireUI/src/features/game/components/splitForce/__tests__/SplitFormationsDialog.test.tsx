import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import type { SplitFormationsRequest, SplitOfficer } from "@/features/game/api/splitForceApi";
import type { ForceOrganisation } from "@/features/settlements/components/forces/forceOrganisation";
import { toUnlockedUnitTemplates } from "@/features/settlements/components/forces/unitTemplates";
import { templateSummary } from "@/features/settlements/components/forces/__tests__/unitTemplateFixtures";

import SplitFormationsDialog, { type DivisibleUnit } from "../SplitFormationsDialog";
import type { BattlePiece } from "../splitFormationsModel";
import type { SplitGround } from "../splitLocations";
import { fieldUnit } from "./splitFormationsFixtures";

const { splitFormations, getSplitOfficers, setBattleGroups, splitBattleForce } = vi.hoisted(() => ({
  splitFormations: vi.fn(),
  getSplitOfficers: vi.fn(),
  setBattleGroups: vi.fn(),
  splitBattleForce: vi.fn(),
}));

vi.mock("@/features/game/api/playerBattleMapApi", () => ({ setBattleGroups, splitBattleForce }));
vi.mock("@/features/game/api/splitForceApi", () => ({ splitFormations, getSplitOfficers }));

const [INFANTRY_TEMPLATE] = toUnlockedUnitTemplates([templateSummary(10, "Infantry")]);
const [SETTLER_TEMPLATE] = toUnlockedUnitTemplates([templateSummary(20, "Settler")]);
const INFANTRY: ForceOrganisation = {
  kind: "commissioned",
  tiers: [
    { name: "Company", namePlural: "Companies", multiplier: 10, size: 10 },
    { name: "Platoon", namePlural: "Platoons", multiplier: 5, size: 50 },
  ],
};
const SETTLERS: ForceOrganisation = { kind: "unled", baseSize: 25, defaultSize: 200, maximumSize: 200, countsTowardsCommandLimit: false };

const PLATOON: DivisibleUnit = { unit: fieldUnit({ id: 1 }), template: INFANTRY_TEMPLATE, organisation: INFANTRY };
const SETTLER_UNIT: DivisibleUnit = { unit: fieldUnit({ id: 2 }), template: SETTLER_TEMPLATE, organisation: SETTLERS };

const CAPTAIN: SplitOfficer = { id: 1, superiorOfficerId: null, movementDomain: "Land", level: 2, title: "Captain", maxSoldiers: 220, units: [] };
const LIEUTENANTS = [30, 20].map(
  (troops, index): SplitOfficer => ({
    id: index + 2,
    superiorOfficerId: 1,
    movementDomain: "Land",
    level: 1,
    title: "Lieutenant",
    maxSoldiers: 44,
    units: [{ unitInstanceId: 1, troops }],
  }),
);

function renderDialog(units: readonly DivisibleUnit[] = [PLATOON, SETTLER_UNIT], battlePieces?: readonly BattlePiece[]) {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false }, mutations: { retry: false } } });
  const onClose = vi.fn();
  const onSplit = vi.fn();

  render(
    <QueryClientProvider client={queryClient}>
      <SplitFormationsDialog units={units} forceName="Vanguard" commandId={101} battlePieces={battlePieces} gameId={1} playerId={1} onClose={onClose} onSplit={onSplit} />
    </QueryClientProvider>,
  );

  return { user: userEvent.setup(), onClose, onSplit };
}

/** Waits for the officers, since the tree is redrawn beneath them once they are read. */
async function renderLoadedDialog(units?: readonly DivisibleUnit[]) {
  const dialog = renderDialog(units);
  await screen.findByText("Captain");

  return dialog;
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
    getSplitOfficers.mockReset();
    getSplitOfficers.mockResolvedValue([CAPTAIN, ...LIEUTENANTS]);
  });

  it("gives each Force its officers as it is divided, a lone unit included", async () => {
    const { user } = renderDialog();

    expect(await within(trees()[0]).findByText("Captain")).toBeInTheDocument();
    expect(within(trees()[0]).getAllByText("Lieutenant")).toHaveLength(2);

    await user.click(cutLine(trees()[0], "Company"));

    expect(within(trees()[0]).getByText("Captain")).toBeInTheDocument();
    expect(within(trees()[0]).getByText("Lieutenant")).toBeInTheDocument();
    expect(within(trees()[1]).getByText("Lieutenant")).toBeInTheDocument();
  });

  it("splits only once every Force with soldiers has an officer, and says which has none", async () => {
    getSplitOfficers.mockResolvedValue([CAPTAIN]);
    const { user } = renderDialog();
    await within(trees()[0]).findByText("Captain");

    await user.click(cutLine(trees()[0], "Company"));

    expect(within(trees()[0]).queryByText("No officer can lead this force")).not.toBeInTheDocument();
    expect(within(trees()[1]).getByText("No officer can lead this force")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeDisabled();

    await user.click(screen.getByRole("button", { name: "Reset" }));
    await user.click(cutLine(trees()[0], "Settler group"));

    expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeEnabled();
  });

  it("does not split while the officers cannot be read", async () => {
    getSplitOfficers.mockRejectedValue(new Error("offline"));
    const { user } = renderDialog();

    await user.click(cutLine(trees()[0], "Company"));

    expect(await screen.findByText("This force's officers could not be loaded.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeDisabled();
  });

  it("opens on the Force as one tree, with nothing yet to split", () => {
    renderDialog();

    expect(trees()).toHaveLength(1);
    expect(within(trees()[0]).getByText("Infantry Platoon")).toBeInTheDocument();
    expect(within(trees()[0]).getByText("Settler")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Split" })).toBeDisabled();
  });

  it.each(["Infantry Platoon", "Company", "Settler group"])("cuts out a %s as a Force of its own", async (name) => {
    const { user } = await renderLoadedDialog();

    await user.click(cutLine(trees()[0], name));

    expect(trees()).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeEnabled();
  });

  it("moves a formation dragged onto another tree, and rejoins it when it is dragged back", async () => {
    const { user } = await renderLoadedDialog();

    await user.click(cutLine(trees()[0], "Settler"));
    drag(trees()[0], "Company", trees()[1]);

    // The one left without its Lieutenant is under the Captain, as a unit's share by itself.
    expect(within(trees()[0]).getAllByText(/Company$/)).toHaveLength(4);
    expect(within(trees()[1]).getByText("Infantry Company")).toBeInTheDocument();

    drag(trees()[1], "Infantry Company", trees()[0]);

    expect(within(trees()[0]).getAllByText("Company")).toHaveLength(5);
    expect(within(trees()[1]).queryByText("Infantry Company")).not.toBeInTheDocument();
  });

  it("removes a tree when its last piece is dragged out", async () => {
    const { user } = await renderLoadedDialog();

    await user.click(cutLine(trees()[0], "Settler"));
    drag(trees()[1], "Settler", trees()[0]);

    expect(trees()).toHaveLength(1);
  });

  it("joins two trees with the plus between them", async () => {
    const { user } = await renderLoadedDialog();

    await user.click(cutLine(trees()[0], "Company"));
    await user.click(screen.getByRole("button", { name: "Join force 1 and force 2" }));

    expect(trees()).toHaveLength(1);
    expect(within(trees()[0]).getAllByText("Company")).toHaveLength(5);
  });

  it("sends every unit and the division as composed", async () => {
    const { user, onSplit, onClose } = await renderLoadedDialog();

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
    const { user } = await renderLoadedDialog([PLATOON, { ...SETTLER_UNIT, unit: fieldUnit({ id: 2, initialStrength: 200, healthyTroops: 150 }) }]);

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

  it.each([50, 74, 100, 190])("divides a lone settler party of %i down to its base groups, and puts it back together", async (troops) => {
    const { user, onSplit } = renderDialog([{ ...SETTLER_UNIT, unit: fieldUnit({ id: 2, initialStrength: 200, healthyTroops: troops - 10, injuredTroops: 10 }) }]);
    const forceCount = Math.floor(troops / 25);

    async function cutEveryGroup() {
      for (let count = 1; count < forceCount; count++) {
        await user.click(cutLine(trees()[0], "Settler group"));
      }
    }

    await cutEveryGroup();

    expect(trees()).toHaveLength(forceCount);
    expect(screen.queryByRole("button", { name: /^Cut out/ })).not.toBeInTheDocument();

    for (let count = 1; count < forceCount; count++) {
      await user.click(screen.getByRole("button", { name: "Join force 1 and force 2" }));
    }

    expect(trees()).toHaveLength(1);
    expect(screen.getByRole("button", { name: "Split" })).toBeDisabled();

    await cutEveryGroup();
    await user.click(screen.getByRole("button", { name: `Split into ${forceCount} forces` }));
    await waitFor(() => expect(onSplit).toHaveBeenCalledWith(`Force split into ${forceCount} forces.`));

    const pieces = (splitFormations.mock.calls[0][0] as SplitFormationsRequest).groups.flatMap((group) => group.pieces);

    expect(pieces).toHaveLength(forceCount);
    expect(pieces.reduce((total, piece) => total + piece.size, 0)).toBe(troops);
    expect(pieces.every((piece) => piece.size >= 25)).toBe(true);
    expect(pieces.filter((piece) => piece.size % 25 !== 0)).toHaveLength(troops % 25 === 0 ? 0 : 1);
    expect(pieces.filter((piece) => piece.keepsOriginal)).toHaveLength(1);
  });

  it.each([
    ["a commissioned", PLATOON],
    ["an unled", SETTLER_UNIT],
  ])("shows the healthy, wounded and lost of %s unit as a health bar", (_, unit) => {
    renderDialog([{ ...unit, unit: fieldUnit({ id: 1, initialStrength: 50, healthyTroops: 30, injuredTroops: 10 }) }]);

    const segments = [...within(trees()[0]).getByTestId("unit-health").querySelectorAll<HTMLElement>(".observed-force__health-fill")];

    expect(segments.map((segment) => segment.style.width)).toEqual(["60%", "20%", "20%"]);
    expect(within(trees()[0]).queryByText(/wounded/)).not.toBeInTheDocument();
  });

  it("puts everything back with Reset", async () => {
    const { user } = await renderLoadedDialog();
    expect(screen.getByRole("button", { name: "Reset" })).toBeDisabled();

    await user.click(cutLine(trees()[0], "Company"));
    await user.click(screen.getByRole("button", { name: "Reset" }));

    expect(trees()).toHaveLength(1);
    expect(within(trees()[0]).getAllByText("Company")).toHaveLength(5);
    expect(screen.getByRole("button", { name: "Reset" })).toBeDisabled();
  });

  it("will not leave a piece with no troops", async () => {
    const mauled: DivisibleUnit = { ...PLATOON, unit: fieldUnit({ id: 1, healthyTroops: 1, injuredTroops: 1 }) };
    const { user } = await renderLoadedDialog([mauled]);

    await user.click(cutLine(trees()[0], "Company"));

    expect(screen.getByText("Too few of Infantry's troops are left to divide it that way.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Split into 2 forces" })).toBeDisabled();
  });

  /** Closing then would hide a refusal. */
  it("stays open while the split is being sent", async () => {
    splitFormations.mockReturnValue(new Promise(() => {}));
    const { user, onClose } = await renderLoadedDialog();

    await user.click(cutLine(trees()[0], "Company"));
    await user.click(screen.getByRole("button", { name: "Split into 2 forces" }));
    await user.keyboard("{Escape}");
    await user.click(screen.getByRole("button", { name: "Close" }));

    expect(onClose).not.toHaveBeenCalled();
  });

  it("shows a refusal in the server's own words", async () => {
    splitFormations.mockRejectedValue(new Error("Infantry is in battle."));
    const { user, onSplit } = await renderLoadedDialog();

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
        { unitInstanceId: 2, size: 50, battleGroupNumber: 1 },
      ]);

      expect(within(trees()[1]).queryByRole("button", { name: /^Cut out Settler/ })).not.toBeInTheDocument();

      await user.click(cutLine(trees()[0], "Company"));
      await user.click(screen.getByRole("button", { name: "Split into 3 forces" }));

      await waitFor(() => expect(onClose).toHaveBeenCalledOnce());
      expect(setBattleGroups).toHaveBeenCalledWith([
        { pieces: [{ unitInstanceId: 1, size: 40 }] },
        { pieces: [{ unitInstanceId: 1, size: 10 }] },
        { pieces: [{ unitInstanceId: 2, size: 50 }] },
      ]);
      expect(splitFormations).not.toHaveBeenCalled();
    });

    it("joins only forces of one unit type", () => {
      renderDialog(
        [PLATOON, { ...PLATOON, unit: fieldUnit({ id: 3 }) }, SETTLER_UNIT],
        [
          { unitInstanceId: 1, size: 50, battleGroupNumber: null },
          { unitInstanceId: 3, size: 50, battleGroupNumber: 1 },
          { unitInstanceId: 2, size: 50, battleGroupNumber: 2 },
        ],
      );

      expect(screen.getByRole("button", { name: "Join force 1 and force 2" })).toBeInTheDocument();
      expect(screen.queryByRole("button", { name: "Join force 2 and force 3" })).not.toBeInTheDocument();

      drag(trees()[0], "Infantry Platoon", trees()[2]);
      expect(trees()).toHaveLength(3);

      drag(trees()[0], "Infantry Platoon", trees()[1]);
      expect(trees()).toHaveLength(2);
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
      const { user } = renderDialog(
        [PLATOON, { ...PLATOON, unit: fieldUnit({ id: 2 }) }],
        [
          { unitInstanceId: 1, size: 50, battleGroupNumber: null },
          { unitInstanceId: 2, size: 50, battleGroupNumber: 1 },
        ],
      );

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

  it.each<[string, BattlePiece[] | undefined]>([
    ["on the campaign map", undefined],
    ["before deployment", [{ unitInstanceId: 1, size: 50, battleGroupNumber: null }]],
  ])("asks for no destination %s", (_, battlePieces) => {
    renderDialog([PLATOON], battlePieces);

    expect(screen.queryByRole("group", { name: "Select destination after split" })).not.toBeInTheDocument();
  });

  describe("on the battle map", () => {
    const BOG = "Settler #2: Cannot enter bog.";
    const LOCATIONS = ["North-West", "North", "North-East", "West", "Current", "East", "South-West", "South", "South-East"];
    const INFANTRY_501: DivisibleUnit = { ...PLATOON, unit: fieldUnit({ id: 501 }) };
    const SETTLER_502: DivisibleUnit = { ...SETTLER_UNIT, unit: fieldUnit({ id: 502 }) };
    const INFANTRY_502: DivisibleUnit = { ...PLATOON, unit: fieldUnit({ id: 502 }) };
    const INFANTRY_503: DivisibleUnit = { ...PLATOON, unit: fieldUnit({ id: 503 }) };

    /** Stands at (4, 3), with everything open but East, which is closed to 502. */
    const GROUND: SplitGround = {
      origin: { x: 4, y: 3 },
      steps: LOCATIONS.flatMap((name, index) => {
        const entryRefusals = name === "East" ? [{ battleUnitId: 502, reason: BOG }] : [];

        return name === "Current" ? [] : [{ x: 3 + (index % 3), y: 2 + Math.floor(index / 3), cost: null, isBlocked: false, isClosedByTerrain: false, refusals: [], entryRefusals }];
      }),
      tiles: [],
      biomes: [],
    };

    function renderOnMap(units: readonly DivisibleUnit[] = [INFANTRY_501, SETTLER_502]) {
      const onClose = vi.fn();
      const onSplitOnMap = vi.fn();

      render(
        <QueryClientProvider client={new QueryClient()}>
          <SplitFormationsDialog units={units} forceName="Vanguard" ground={GROUND} gameId={1} playerId={1} onClose={onClose} onSplitOnMap={onSplitOnMap} />
        </QueryClientProvider>,
      );

      return { user: userEvent.setup(), onClose, onSplitOnMap };
    }

    const location = (name: string) => screen.getByRole("group", { name });
    const splitButton = () => screen.getByRole("button", { name: /^Split/ });

    /** Drags a Force's label out of its tree or tile, dropping it only where a browser would. */
    function place(label: string, target: string, source: HTMLElement = location(label)) {
      const dataTransfer = { setData: vi.fn(), effectAllowed: "" };
      const handle = within(source).getByText(label);

      fireEvent.dragStart(handle, { dataTransfer });

      if (!fireEvent.dragOver(location(target), { dataTransfer })) {
        fireEvent.drop(location(target), { dataTransfer });
      }

      fireEvent.dragEnd(handle, { dataTransfer });
    }

    beforeEach(() => {
      splitBattleForce.mockReset();
      splitBattleForce.mockResolvedValue(undefined);
    });

    it.each<[string, DivisibleUnit, boolean]>([
      ["cuts a unit into its formations", INFANTRY_501, true],
      ["moves a unit that does not fit the tiers whole", { ...PLATOON, unit: fieldUnit({ id: 501, initialStrength: 46 }) }, false],
      ["moves an unled unit whole", SETTLER_502, false],
    ])("%s", (_, unit, hasFormations) => {
      renderOnMap([unit, { ...SETTLER_502, unit: fieldUnit({ id: 504 }) }]);

      // Each of the two units has one line of its own.
      expect(within(trees()[0]).getAllByRole("button", { name: /^Cut out/ }).length > 2).toBe(hasFormations);
    });

    it("sends the size of each piece, with the pieces of a unit that share a force as one", async () => {
      const { user, onSplitOnMap } = renderOnMap([INFANTRY_501, INFANTRY_502]);

      await user.click(cutLine(trees()[0], "Company"));
      await user.click(cutLine(trees()[0], "Company"));
      drag(trees()[2], "Infantry Company", trees()[1]);
      place("Force 2", "North");
      await user.click(splitButton());

      await waitFor(() =>
        expect(splitBattleForce).toHaveBeenCalledWith([
          {
            pieces: [
              { battleUnitId: 501, size: 30 },
              { battleUnitId: 502, size: 50 },
            ],
            direction: null,
          },
          { pieces: [{ battleUnitId: 501, size: 20 }], direction: "North" },
        ]),
      );
      await waitFor(() => expect(onSplitOnMap).toHaveBeenCalledWith([501, 502]));
    });

    it("splits only once every part is of one unit type", async () => {
      const { user } = renderOnMap([INFANTRY_501, SETTLER_502, INFANTRY_503]);
      const warning = "A tile can only hold one type of unit. Separate the types before splitting.";

      await user.click(cutLine(trees()[0], "Infantry Platoon"));
      place("Force 2", "North");

      expect(screen.getByText(warning)).toBeInTheDocument();
      expect(splitButton()).toBeDisabled();

      await user.click(cutLine(trees()[0], "Settler"));
      place("Force 2", "South");

      expect(screen.queryByText(warning)).not.toBeInTheDocument();
      expect(splitButton()).toBeEnabled();
    });

    it("judges a tile for a formation as for the unit it was cut from", async () => {
      const { user } = renderOnMap([INFANTRY_502]);
      await user.click(cutLine(trees()[0], "Company"));

      place("Force 2", "East");
      expect(within(location("East")).queryByText("Force 2")).not.toBeInTheDocument();

      place("Force 2", "North");
      expect(within(location("North")).getByText("Force 2")).toBeInTheDocument();
    });

    it("shows the nine tiles by name, in reading order", () => {
      renderOnMap();

      const tiles = within(location("Select destination after split")).getAllByRole("group");

      expect(tiles.map((tile) => tile.getAttribute("aria-label"))).toEqual(LOCATIONS);
    });

    it("splits once every part but the first has been dragged onto a tile", async () => {
      // The settlers have had losses, but move at the size they were recruited at.
      const { user, onClose, onSplitOnMap } = renderOnMap([INFANTRY_501, { ...SETTLER_502, unit: fieldUnit({ id: 502, healthyTroops: 30 }) }]);

      await user.click(cutLine(trees()[0], "Settler"));
      expect(splitButton()).toBeDisabled();

      place("Force 2", "North");
      await user.click(splitButton());

      await waitFor(() => expect(onClose).toHaveBeenCalledOnce());
      expect(splitBattleForce).toHaveBeenCalledWith([
        { pieces: [{ battleUnitId: 501, size: 50 }], direction: null },
        { pieces: [{ battleUnitId: 502, size: 50 }], direction: "North" },
      ]);
      expect(onSplitOnMap).toHaveBeenCalledWith([501]);
    });

    it("opens with Force 1 fixed to the current tile", async () => {
      const { user } = renderOnMap();
      await user.click(cutLine(trees()[0], "Settler"));

      expect(within(location("Current")).getByText("Force 1")).toHaveAttribute("draggable", "false");
      expect(within(trees()[0]).getByText("Force 1")).toHaveAttribute("draggable", "false");
      expect(within(trees()[1]).getByText("Force 2")).toHaveAttribute("draggable", "true");
    });

    it("ticks each part that has a destination, and asks for one until then", async () => {
      const { user } = renderOnMap();
      await user.click(cutLine(trees()[0], "Settler"));

      expect(within(trees()[0]).getByRole("img", { name: "Destination selected" })).toBeInTheDocument();
      expect(within(trees()[1]).getByText("Please select destination")).toBeInTheDocument();

      place("Force 2", "North");

      expect(within(trees()[1]).getByRole("img", { name: "Destination selected" })).toBeInTheDocument();
      expect(screen.queryByText("Please select destination")).not.toBeInTheDocument();
    });

    it("forgets the destinations on Reset", async () => {
      const { user } = renderOnMap();
      await user.click(cutLine(trees()[0], "Settler"));
      place("Force 2", "North");

      await user.click(screen.getByRole("button", { name: "Reset" }));
      await user.click(cutLine(trees()[0], "Settler"));

      expect(within(trees()[1]).getByText("Please select destination")).toBeInTheDocument();
      expect(within(location("North")).queryByText("Force 2")).not.toBeInTheDocument();
    });

    it("lets no other part take the current tile", async () => {
      const { user } = renderOnMap();
      await user.click(cutLine(trees()[0], "Settler"));

      place("Force 2", "Current");

      expect(within(location("Current")).getByText("Force 1")).toBeInTheDocument();
      expect(within(location("Current")).queryByText("Force 2")).not.toBeInTheDocument();
    });

    it("keeps the next part on the current tile when the first is emptied into it", async () => {
      const { user } = renderOnMap([INFANTRY_501, INFANTRY_502, INFANTRY_503]);
      await user.click(cutLine(trees()[0], "Infantry Platoon"));
      place("Force 2", "North");

      drag(trees()[0], "Infantry Platoon", trees()[1]);
      drag(trees()[0], "Infantry Platoon", trees()[1]);

      expect(trees()).toHaveLength(1);
      expect(within(location("Current")).getByText("Force 1")).toBeInTheDocument();
      expect(within(location("North")).queryByText(/^Force/)).not.toBeInTheDocument();
    });

    it("takes no part on a tile closed to it, and says why", async () => {
      const { user } = renderOnMap([INFANTRY_501, SETTLER_502, INFANTRY_503]);
      await user.click(cutLine(trees()[0], "Settler"));
      // A new part goes directly right of the one it was cut from, so the Settler is now Force 3.
      await user.click(cutLine(trees()[0], "Infantry Platoon"));

      fireEvent.dragStart(within(location("Force 3")).getByText("Force 3"), { dataTransfer: { setData: vi.fn(), effectAllowed: "" } });
      expect(location("East")).toHaveAttribute("aria-disabled", "true");
      expect(within(location("East")).getByTestId("closed-tile-hatch")).toBeInTheDocument();
      expect(screen.getAllByTestId("closed-tile-hatch")).toHaveLength(1);
      fireEvent.mouseOver(within(location("East")).getByTitle("Unexplored"));
      expect(screen.getByRole("tooltip")).toHaveTextContent(BOG);

      place("Force 3", "East");
      expect(within(location("East")).queryByText("Force 3")).not.toBeInTheDocument();

      place("Force 2", "East");
      expect(within(location("East")).getByText("Force 2")).toBeInTheDocument();
    });

    it("puts a part in the place of the one already on the tile", async () => {
      const { user } = renderOnMap([INFANTRY_501, SETTLER_502, INFANTRY_503]);
      await user.click(cutLine(trees()[0], "Settler"));
      await user.click(cutLine(trees()[0], "Infantry Platoon"));

      place("Force 2", "North");
      place("Force 3", "North");

      expect(within(location("North")).getByText("Force 3")).toBeInTheDocument();
      expect(within(location("North")).queryByText("Force 2")).not.toBeInTheDocument();
    });

    it("moves a part from one tile to another", async () => {
      const { user } = renderOnMap();
      await user.click(cutLine(trees()[0], "Settler"));

      place("Force 2", "North");
      place("Force 2", "South", location("North"));

      expect(within(location("North")).queryByText("Force 2")).not.toBeInTheDocument();
      expect(within(location("South")).getByText("Force 2")).toBeInTheDocument();
    });

    it("takes a part off its tile when a unit that cannot enter it joins", async () => {
      const { user } = renderOnMap([INFANTRY_503, INFANTRY_502, INFANTRY_501]);
      await user.click(cutLine(trees()[0], "Infantry Platoon"));
      place("Force 2", "East");
      expect(within(location("East")).getByText("Force 2")).toBeInTheDocument();

      drag(trees()[0], "Infantry Platoon", trees()[1]);

      expect(within(location("East")).queryByText("Force 2")).not.toBeInTheDocument();
    });

    it("frees a tile when the part on it is joined to another", async () => {
      const { user } = renderOnMap([INFANTRY_501, INFANTRY_502]);
      await user.click(cutLine(trees()[0], "Infantry Platoon"));
      place("Force 2", "North");

      await user.click(screen.getByRole("button", { name: "Join force 1 and force 2" }));

      expect(within(location("Current")).getByText("Force 1")).toBeInTheDocument();
      expect(within(location("North")).queryByText(/^Force/)).not.toBeInTheDocument();
    });

    it("cuts out no more than nine parts", async () => {
      const { user } = renderOnMap(Array.from({ length: 10 }, (_, index) => ({ ...SETTLER_UNIT, unit: fieldUnit({ id: 601 + index }) })));

      for (let cuts = 0; cuts < 9; cuts++) {
        await user.click(cutLine(trees()[0], "Settler"));
      }

      expect(trees()).toHaveLength(9);
      expect(screen.getByText("Nine is the most forces this can be split into, one for each tile.")).toBeInTheDocument();
    });

    it("stays open and says why when the split is refused", async () => {
      splitBattleForce.mockRejectedValue(new Error("Another force is already on that tile."));
      const { user, onClose } = renderOnMap();

      await user.click(cutLine(trees()[0], "Settler"));
      place("Force 2", "North");
      await user.click(splitButton());

      expect(await screen.findByText("Another force is already on that tile.")).toBeInTheDocument();
      expect(onClose).not.toHaveBeenCalled();
    });
  });
});
