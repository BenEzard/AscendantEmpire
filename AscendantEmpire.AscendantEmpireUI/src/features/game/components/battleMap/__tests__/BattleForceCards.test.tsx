import { render, screen, within } from "@testing-library/react";
import type { OwnBattleMapUnit } from "@/features/game/api/playerBattleMapApi";
import BattleForcesPanel from "../BattleForcesPanel";
import BattleForceToolbar from "../BattleForceToolbar";
import { commandOf, ownUnit, undeployedUnit } from "./battleMapFixtures";

const NAMES = new Map([
  [4, "Settler"],
  [5, "Spearman"],
  [6, "Archer"],
]);

const unitOf = (id: number, overrides: Partial<OwnBattleMapUnit>): OwnBattleMapUnit => ({ ...ownUnit(id, 9, 4), ...overrides });

/** Every mix of these templates, up to three Units strong. */
const TEMPLATE_MIXES = [4, 5, 6].flatMap((a) => [[a], ...[4, 5, 6].flatMap((b) => [[a, b], ...[4, 5, 6].map((c) => [a, b, c])])]);

describe("BattleForceToolbar", () => {
  it.each(TEMPLATE_MIXES.map((templates) => [templates]))("shows a Command of %j as one card for each template with its healthy and injured troops added up, and its least movement once, outside the cards only when it has several Units", (templates) => {
    const units = templates.map((unitTemplateId, index) =>
      unitOf(index + 1, { unitTemplateId, healthyTroops: 10 ** index, injuredTroops: 2 * 10 ** index, battleMovementRemaining: 3 - index }),
    );
    render(<BattleForceToolbar units={units} ownPieces={units} unitNameByUnitTemplateId={NAMES} onShowUnit={vi.fn()} />);

    const expected = [...new Set(templates)].map((template) => {
      const ofType = units.filter((unit) => unit.unitTemplateId === template);
      const healthy = ofType.reduce((sum, unit) => sum + unit.healthyTroops, 0);
      const injured = ofType.reduce((sum, unit) => sum + unit.injuredTroops, 0);

      expect(screen.getByText(`${healthy}/${injured}`)).toBeInTheDocument();

      return `${NAMES.get(template)}: ${healthy} healthy, ${injured} injured${units.length > 1 ? "" : ", 3 / 6 movement points"}`;
    });

    const movement = screen.getByText(/MP$/);
    expect(movement).toHaveTextContent(`${Math.min(...units.map((unit) => unit.battleMovementRemaining))} / 6 MP`);
    expect(movement.closest("button") == null).toBe(units.length > 1);

    expect(
      screen
        .getAllByRole("button")
        .map((card) => card.getAttribute("aria-label"))
        .sort(),
    ).toEqual(expected.sort());
  });
});

describe("BattleForcesPanel", () => {
  const UNITS = [
    unitOf(1, { commandId: commandOf(1) }),
    unitOf(2, {}),
    unitOf(3, {}),
    unitOf(4, { battleGroupNumber: 1 }),
    unitOf(5, { commandId: commandOf(1), unitInstanceId: 1, battleGroupNumber: 1 }),
  ];
  const GROUPS = [[1], [2, 3], [4], [5]];

  // Healthy troops equal the id, so a card's label says which Unit it is.
  const idOf = (card: HTMLElement) => Number(/: (\d+) healthy/.exec(card.getAttribute("aria-label")!)![1]);
  const idsIn = (element: HTMLElement) => within(element).getAllByRole("button").map(idOf).sort();
  const groupsIn = (sectionName: string) => {
    const section = screen.queryByRole("region", { name: sectionName });

    return section ? within(section).getAllByRole("group").map(idsIn).sort() : [];
  };

  it.each([[[]], ...GROUPS.map((group) => [group])])("keeps every group together and apart from the selected one, with %j selected", (selected: number[]) => {
    render(<BattleForcesPanel units={UNITS} ownPieces={UNITS} selectedUnitIds={new Set(selected)} unitNameByUnitTemplateId={NAMES} onShowUnit={vi.fn()} />);

    expect(groupsIn("Selected Force")).toEqual(GROUPS.filter((group) => group === selected));
    expect(groupsIn(selected.length > 0 ? "Other deployed Forces" : "Deployed Forces")).toEqual(GROUPS.filter((group) => group !== selected));
  });

  it.each(UNITS.map((unit) => [unit.id]))("fades only the group that moves with Unit %i when it has no movement left, and not the rest of its Command", (spentId) => {
    const units = UNITS.map((unit) => (unit.id === spentId ? { ...unit, battleMovementRemaining: 0 } : unit));
    render(<BattleForcesPanel units={units} ownPieces={units} selectedUnitIds={new Set()} unitNameByUnitTemplateId={NAMES} onShowUnit={vi.fn()} />);

    const faded = screen.getAllByRole("button").filter((card) => card.querySelector(".force-selection-toolbar__marker--spent"));

    expect(faded.map(idOf).sort()).toEqual(GROUPS.find((group) => group.includes(spentId)));
  });

  it.each(GROUPS.map((group) => [group]))("shows the least movement of the group %j once, outside the cards only for a Force of several Units", (ids) => {
    const group = UNITS.filter((unit) => ids.includes(unit.id)).map((unit) => ({ ...unit, battleMovementRemaining: unit.id }));
    render(<BattleForcesPanel units={group} ownPieces={UNITS} selectedUnitIds={new Set()} unitNameByUnitTemplateId={NAMES} onShowUnit={vi.fn()} />);

    const movement = screen.getByText(/MP$/);
    expect(movement).toHaveTextContent(`${Math.min(...ids)} / 6 MP`);
    expect(movement.closest("button") == null).toBe(group[0].commandId !== commandOf(1));
  });

  it("says when no Force is deployed", () => {
    render(<BattleForcesPanel units={[]} ownPieces={[]} selectedUnitIds={new Set()} onShowUnit={vi.fn()} />);

    expect(screen.getByText("No Forces deployed.")).toBeInTheDocument();
  });
});

describe("the border round a Force", () => {
  it.each([
    { force: "a Command of one Unit", others: [], hasBorder: false },
    { force: "a Command of several Units", others: [unitOf(2, {})], hasBorder: true },
    { force: "the one deployed Unit of a Command of several", others: [undeployedUnit(2, "West", { commandId: 9 })], hasBorder: true },
  ])("is $hasBorder for $force, on the toolbar and in the panel", ({ others, hasBorder }) => {
    const unit = unitOf(1, {});
    const ownPieces = [unit, ...others];
    render(<BattleForceToolbar units={[unit]} ownPieces={ownPieces} onShowUnit={vi.fn()} />);
    render(<BattleForcesPanel units={[unit]} ownPieces={ownPieces} selectedUnitIds={new Set()} onShowUnit={vi.fn()} />);

    const groups = [screen.getByRole("group", { name: "Selected force" }).firstElementChild, screen.getByRole("group", { name: "Command" })];

    expect(groups.map((group) => group?.classList.contains("force-selection-toolbar__group--command"))).toEqual([hasBorder, hasBorder]);
  });
});
