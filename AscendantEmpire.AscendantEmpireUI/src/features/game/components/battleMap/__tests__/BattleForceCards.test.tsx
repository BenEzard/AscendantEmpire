import { render, screen, within } from "@testing-library/react";
import type { OwnBattleMapUnit } from "@/features/game/api/playerBattleMapApi";
import BattleForcesPanel from "../BattleForcesPanel";
import BattleForceToolbar from "../BattleForceToolbar";
import { ownUnit } from "./battleMapFixtures";

const NAMES = new Map([
  [4, "Settler"],
  [5, "Spearman"],
  [6, "Archer"],
]);

const unitOf = (id: number, overrides: Partial<OwnBattleMapUnit>): OwnBattleMapUnit => ({ ...ownUnit(id, 9, 4), ...overrides });

/** Every mix of these templates, up to three Units strong. */
const TEMPLATE_MIXES = [4, 5, 6].flatMap((a) => [[a], ...[4, 5, 6].flatMap((b) => [[a, b], ...[4, 5, 6].map((c) => [a, b, c])])]);

describe("BattleForceToolbar", () => {
  it.each(TEMPLATE_MIXES.map((templates) => [templates]))("shows a Command of %j as one card for each template with its troops added up, and its least movement once", (templates) => {
    const units = templates.map((unitTemplateId, index) =>
      unitOf(index + 1, { unitTemplateId, healthyTroops: 10 ** index, injuredTroops: 2 * 10 ** index, battleMovementRemaining: 3 - index }),
    );
    render(<BattleForceToolbar units={units} unitNameByUnitTemplateId={NAMES} onShowUnit={vi.fn()} />);

    const expected = [...new Set(templates)].map((template) => {
      const ofType = units.filter((unit) => unit.unitTemplateId === template);
      const troops = ofType.reduce((sum, unit) => sum + unit.healthyTroops + unit.injuredTroops, 0);

      return `${NAMES.get(template)}: ${troops} troops`;
    });

    const movement = screen.getByText(/MP$/);
    expect(movement).toHaveTextContent(`${Math.min(...units.map((unit) => unit.battleMovementRemaining))} / 6 MP`);
    expect(movement.closest("button")).toBeNull();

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
    unitOf(1, { commandId: null }),
    unitOf(2, {}),
    unitOf(3, {}),
    unitOf(4, { battleGroupNumber: 1 }),
    unitOf(5, { commandId: null, unitInstanceId: 1, battleGroupNumber: 1 }),
  ];
  const GROUPS = [[1], [2, 3], [4], [5]];

  // Troops equal the id, so a card's label says which Unit it is.
  const idsIn = (element: HTMLElement) => within(element).getAllByRole("img").map((card) => Number(/: (\d+) troops/.exec(card.getAttribute("aria-label")!)![1])).sort();
  const groupsIn = (sectionName: string) => {
    const section = screen.queryByRole("region", { name: sectionName });

    return section ? within(section).getAllByRole("group").map(idsIn).sort() : [];
  };

  it.each([[[]], ...GROUPS.map((group) => [group])])("keeps every group together and apart from the selected one, with %j selected", (selected: number[]) => {
    render(<BattleForcesPanel units={UNITS} selectedUnitIds={new Set(selected)} unitNameByUnitTemplateId={NAMES} />);

    expect(groupsIn("Selected Force")).toEqual(GROUPS.filter((group) => group === selected));
    expect(groupsIn(selected.length > 0 ? "Other deployed Forces" : "Deployed Forces")).toEqual(GROUPS.filter((group) => group !== selected));
    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });

  it.each(GROUPS.map((group) => [group]))("shows the least movement of the group %j once, outside the cards only for a Command", (ids) => {
    const group = UNITS.filter((unit) => ids.includes(unit.id)).map((unit) => ({ ...unit, battleMovementRemaining: unit.id }));
    render(<BattleForcesPanel units={group} selectedUnitIds={new Set()} unitNameByUnitTemplateId={NAMES} />);

    const movement = screen.getByText(/MP$/);
    expect(movement).toHaveTextContent(`${Math.min(...ids)} / 6 MP`);
    expect(movement.closest('[role="img"]') == null).toBe(group[0].commandId != null);
  });

  it("says when no Force is deployed", () => {
    render(<BattleForcesPanel units={[]} selectedUnitIds={new Set()} />);

    expect(screen.getByText("No Forces deployed.")).toBeInTheDocument();
  });
});
