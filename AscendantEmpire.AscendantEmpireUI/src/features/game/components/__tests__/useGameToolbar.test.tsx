import { renderHook } from "@testing-library/react";
import type { ToolBarGroup } from "@/components/ui/toolbar/Toolbar";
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

function renderToolbar(assetMetaCategories: PlayerAssetMetaCategory[]): ToolBarGroup[] {
  const { result } = renderHook(() =>
    useGameToolbar({
      gameOpen: true,
      onOpenGame: noop,
      onCloseGame: noop,
      onClearVision: noop,
      visionActive: false,
      onToggleVision: noop,
      onOpenVisionSettings: noop,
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
      onEndTurnAndSwitchPlayer: noop,
      onEndRoundAndReturnToPlayer: noop,
      devSwitchInProgress: false,
    }),
  );

  return result.current;
}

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
});
