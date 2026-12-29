import { render, renderHook, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import ToolBar, { type ToolBarButton, type ToolBarGroup } from "@/components/ui/toolbar/Toolbar";
import type { PlayerAssetMetaCategory } from "@/features/game/api/playerAssetsApi";
import { useGameToolbar } from "../useGameToolbar";

const CONSTRUCTION: PlayerAssetMetaCategory = {
  id: 1,
  code: "ConstructionMaterials",
  displayName: "Construction Materials",
  iconPath: "/resources/wood/oak-log_40px.png",
  sortOrder: 1,
  categories: [],
};

const noop = () => {};

function renderToolbar(assetMetaCategories: PlayerAssetMetaCategory[], overrides: Partial<Parameters<typeof useGameToolbar>[0]> = {}): ToolBarGroup[] {
  const { result } = renderHook(() =>
    useGameToolbar({
      gameOpen: true,
      battleMapOpen: false,
      onOpenGame: noop,
      onCloseGame: noop,
      onClearVision: noop,
      visionActive: false,
      onToggleVision: noop,
      onOpenVisionSettings: noop,
      checkBattleVisionActive: false,
      onToggleCheckBattleVision: noop,
      assetMetaCategories,
      openAssetMetaCategoryCode: null,
      onToggleAssetPanel: noop,
      unitDesignActive: false,
      onToggleUnitDesign: noop,
      onEndTurn: noop,
      militaryAdvisorActive: false,
      onToggleMilitaryAdvisor: noop,
      scienceAdvisorActive: false,
      onToggleScienceAdvisor: noop,
      domesticAdvisorActive: true,
      onToggleDomesticAdvisor: noop,
      foreignAdvisorActive: false,
      onToggleForeignAdvisor: noop,
      onEndTurnAndSwitchPlayer: noop,
      onEndRoundAndReturnToPlayer: noop,
      devSwitchInProgress: false,
      shownBattleTurn: null,
      ...overrides,
    }),
  );

  return result.current;
}

const buttonIn = (groups: ToolBarGroup[], key: string): ToolBarButton | undefined => groups.flatMap((group) => group.buttons).find((button) => button.key === key);

/**
 * The Resources group is built entirely from the Player's unlocked meta-categories, and the server withholds one whose panel would be empty. A
 * ToolBar group renders its caption whether or not it holds buttons, so an empty group has to be left out rather than built and rendered bare.
 */
describe("useGameToolbar", () => {
  it("offers no Resources group when the player has no meta-categories to show", () => {
    const groups = renderToolbar([]);

    expect(groups.map((group) => group.caption)).not.toContain("Resources");
  });

  it("offers the Resources group when there is a meta-category to show", () => {
    const groups = renderToolbar([CONSTRUCTION]);

    expect(groups.find((group) => group.caption === "Resources")?.buttons).toHaveLength(1);
  });

  it("offers the Domestic Advisor beside the other advisors, pressed while its dialog is open", () => {
    const groups = renderToolbar([]);

    const domestic = groups.find((group) => group.caption === "Advisors")?.buttons.find((button) => button.key === "domestic-advisor");

    expect(domestic?.tooltip).toBe("Domestic Advisor");
    expect(domestic?.active).toBe(true);
  });

  it("offers the Foreign Advisor among the advisors, pressed while its dialog is open", () => {
    const groups = renderToolbar([], { foreignAdvisorActive: true });

    const foreign = groups.find((group) => group.caption === "Advisors")?.buttons.find((button) => button.key === "foreign-advisor");

    expect(foreign).toMatchObject({ tooltip: "Foreign Advisor", active: true });
  });

  it("offers the battle vision check only while a battle map is open", () => {
    expect(buttonIn(renderToolbar([]), "check-battle-vision")).toBeUndefined();

    const button = buttonIn(renderToolbar([], { battleMapOpen: true, checkBattleVisionActive: true }), "check-battle-vision");

    expect(button).toMatchObject({ tooltip: "Check Battle Vision", active: true });
    expect(button?.disabled).toBeFalsy();
  });

  it("disables the campaign's controls while a battle map is open", () => {
    const groups = renderToolbar([CONSTRUCTION], { battleMapOpen: true });

    const enabled = groups.flatMap((group) => group.buttons).filter((button) => !button.disabled);

    expect(enabled.map((button) => button.key)).toEqual(["game-menu", "check-battle-vision"]);
    expect(buttonIn(groups, "end-turn")?.tooltip).toBe("End Turn (return to the campaign map to end your campaign turn)");
    expect(buttonIn(groups, "unit-design")?.tooltip).toBe("Unit Design (return to the campaign map to use this)");
  });

  // Remove in F-18.
  it.each([
    { situation: "the player's own battle turn", isYourTurn: true, isOrderPending: false, switchDisabled: false, roundDisabled: false },
    { situation: "another player's battle turn", isYourTurn: false, isOrderPending: false, switchDisabled: false, roundDisabled: true },
    { situation: "an order in flight", isYourTurn: true, isOrderPending: true, switchDisabled: true, roundDisabled: true },
  ])("points the hot-seat buttons at the battle during $situation", ({ isYourTurn, isOrderPending, switchDisabled, roundDisabled }) => {
    const groups = renderToolbar([], { battleMapOpen: true, shownBattleTurn: { battleId: 42, isYourTurn, isOrderPending } });

    expect(buttonIn(groups, "end-turn-with-logout")).toMatchObject({ tooltip: "End battle turn with logout", disabled: switchDisabled });
    expect(buttonIn(groups, "end-round-back-to-player")).toMatchObject({ tooltip: "End battle round, back to this player", disabled: roundDisabled });
  });

  it("keeps the campaign's controls as they were with no battle map open", () => {
    const endTurn = buttonIn(renderToolbar([]), "end-turn");

    expect(endTurn?.disabled).toBe(false);
    expect(endTurn?.tooltip).toBe("End Turn");
  });

  it("keeps Open and Close working while a battle map is open", async () => {
    render(<ToolBar groups={renderToolbar([], { battleMapOpen: true })} />);

    await userEvent.click(screen.getByRole("button", { name: /Game/ }));

    expect(screen.getByText("Open").closest("button")).toBeEnabled();
    expect(screen.getByText("Close").closest("button")).toBeEnabled();
    expect(screen.getByText("Clear Vision").closest("button")).toBeDisabled();
  });
});
