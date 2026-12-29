import { useMemo } from "react";
import { FaChessKnight, FaPersonWalkingArrowRight, FaRegFolderOpen } from "react-icons/fa6";
import { GoEye, GoEyeClosed } from "react-icons/go";
import { GiMicroscope } from "react-icons/gi";
import { GrCaretNext, GrPowerCycle } from "react-icons/gr";
import { SlClose } from "react-icons/sl";
import type { ToolBarButton, ToolBarGroup } from "@/components/ui/toolbar/Toolbar";
import { HamburgerMenu } from "@/components/ui";
import { useAccountMenu } from "@/features/auth/hooks/useAccountMenu";
import type { PlayerAssetMetaCategory } from "@/features/game/api/playerAssetsApi";
import { buildAssetToolbarButtons } from "./assetToolbarButtons";
import type { ShownBattleTurn } from "./battleMap/BattleMapScreen";
import { SHOW_DEV_HOT_SEAT_BUTTONS } from "./devHotSeat";
import { SHOW_DEV_API_TOOLS } from "./devTools";

/** What still works while a battle map is shown in place of the campaign map. The game menu disables its own items. */
const BATTLE_MAP_BUTTON_KEYS: ReadonlySet<string> = new Set([
  "game-menu",
  "check-battle-vision",
  // Remove in F-18.
  "end-turn-with-logout",
  "end-round-back-to-player",
]);

/** Matches the 1.5rem the toolbar's glyph icons come out at. */
const ADVISOR_ICON_SIZE = 24;

/** An advisor's image icon. Decorative: the button takes its accessible name from the tooltip. */
function advisorIcon(iconPath: string) {
  return <img src={iconPath} width={ADVISOR_ICON_SIZE} height={ADVISOR_ICON_SIZE} alt="" />;
}

/** Disables a campaign control while a battle map is open. The name stays first in the tooltip, which is also the button's accessible name. */
function disableForBattleMap(button: ToolBarButton): ToolBarButton {
  if (BATTLE_MAP_BUTTON_KEYS.has(button.key)) {
    return button;
  }

  const purpose = button.key === "end-turn" ? "end your campaign turn" : "use this";

  return { ...button, disabled: true, tooltip: `${button.tooltip} (return to the campaign map to ${purpose})`, onMiddleClick: undefined };
}

interface UseGameToolbarArgs {
  gameOpen: boolean;
  /** Whether a battle map is shown in place of the campaign map, which disables the campaign's controls. */
  battleMapOpen: boolean;
  onOpenGame: () => void;
  onCloseGame: () => void;
  onClearVision: () => void;
  visionActive: boolean;
  onToggleVision: () => void;
  onOpenVisionSettings: () => void;
  checkBattleVisionActive: boolean;
  onToggleCheckBattleVision: () => void;
  /** The meta-categories the Player has unlocked, one toolbar button each, in the order the API returned them. */
  assetMetaCategories: PlayerAssetMetaCategory[];
  /** Code of the meta-category whose panel is open, so its button shows as pressed. */
  openAssetMetaCategoryCode: string | null;
  onToggleAssetPanel: (metaCategoryCode: string) => void;
  unitDesignActive: boolean;
  onToggleUnitDesign: () => void;
  onEndTurn: () => void;
  militaryAdvisorActive: boolean;
  onToggleMilitaryAdvisor: () => void;
  scienceAdvisorActive: boolean;
  onToggleScienceAdvisor: () => void;
  domesticAdvisorActive: boolean;
  onToggleDomesticAdvisor: () => void;
  foreignAdvisorActive: boolean;
  onToggleForeignAdvisor: () => void;
  /** Remove in F-18. Ends this player's turn and continues as whoever plays next. */
  onEndTurnAndSwitchPlayer: () => void;
  /** Remove in F-18. Ends every turn until it is this player's turn again, and continues as them. */
  onEndRoundAndReturnToPlayer: () => void;
  /** Remove in F-18. True while a developer switch is in flight, so neither button can be pressed twice. */
  devSwitchInProgress: boolean;
  /** Remove in F-18. The turn on the battle map being shown, which the two buttons act on while it is open. Null when there is none. */
  shownBattleTurn: ShownBattleTurn | null;
}

/** Builds the game screen's toolbar groups (Game menu, Dev Tools, Assets, Structures, Advisors). */
export function useGameToolbar(args: UseGameToolbarArgs): ToolBarGroup[] {
  const {
    gameOpen,
    battleMapOpen,
    onOpenGame,
    onCloseGame,
    onClearVision,
    visionActive,
    onToggleVision,
    onOpenVisionSettings,
    checkBattleVisionActive,
    onToggleCheckBattleVision,
    assetMetaCategories,
    openAssetMetaCategoryCode,
    onToggleAssetPanel,
    unitDesignActive,
    onToggleUnitDesign,
    onEndTurn,
    militaryAdvisorActive,
    onToggleMilitaryAdvisor,
    scienceAdvisorActive,
    onToggleScienceAdvisor,
    domesticAdvisorActive,
    onToggleDomesticAdvisor,
    foreignAdvisorActive,
    onToggleForeignAdvisor,
    onEndTurnAndSwitchPlayer,
    onEndRoundAndReturnToPlayer,
    devSwitchInProgress,
    shownBattleTurn,
  } = args;

  // The signed-in username and the Log out item, shared with every other page's hamburger menu.
  const { headerLabel: accountHeader, group: accountGroup } = useAccountMenu();

  return useMemo<ToolBarGroup[]>(
    () => {
      // Assets — the raw materials a player draws on. One button per meta-category the player has unlocked, each opening its own panel. The API
      // withholds a meta-category whose panel would hold nothing, so this is already only what the player can usefully open.
      const assetButtons = buildAssetToolbarButtons(assetMetaCategories, openAssetMetaCategoryCode, onToggleAssetPanel);

      // Remove in F-18. No turn to end without a game open, and the request would be refused for want of a game token.
      const devSwitchDisabled = !gameOpen || devSwitchInProgress || (battleMapOpen && (shownBattleTurn == null || shownBattleTurn.isOrderPending));

      const groups: ToolBarGroup[] = [
        {
          caption: "Game",
          buttons: [
            {
              key: "game-menu",
              render: () => (
                <HamburgerMenu
                  title="Game menu"
                  tooltip="Game"
                  header={accountHeader}
                  groups={[
                    {
                      label: "Game",
                      items: [
                        // No "New" here: a game is created on the Match Maker screen, which is also where its slots are handed out.
                        { key: "open", icon: <FaRegFolderOpen />, label: "Open", tooltip: "Open Game", onClick: onOpenGame },
                        { key: "close", icon: <SlClose />, label: "Close", tooltip: "Close Game", disabled: !gameOpen, onClick: onCloseGame },
                      ],
                    },
                    {
                      label: "Dev Tools",
                      items: [
                        {
                          key: "clear-vision",
                          icon: <GoEyeClosed />,
                          label: "Clear Vision",
                          tooltip: "Clear Vision",
                          disabled: !gameOpen || battleMapOpen,
                          onClick: onClearVision,
                        },
                      ],
                    },
                    // Log out last, separated from the page's own groups. Absent when logged out.
                    ...(accountGroup ? [accountGroup] : []),
                  ]}
                />
              ),
            },
          ],
        },
        {
          caption: "Dev Tools",
          buttons: [
            {
              key: "vision",
              icon: <GoEye />,
              tooltip: "Check Vision",
              disabled: !gameOpen,
              active: visionActive,
              onClick: onToggleVision,
              onMiddleClick: onOpenVisionSettings,
              middleClickHint: "settings",
            },
            ...(battleMapOpen && SHOW_DEV_API_TOOLS
              ? [
                  {
                    key: "check-battle-vision",
                    icon: <GoEye />,
                    tooltip: "Check Battle Vision",
                    active: checkBattleVisionActive,
                    onClick: onToggleCheckBattleVision,
                  },
                ]
              : []),
            // Remove in F-18. Both hot-seat buttons, and the spread that conditionally includes them, go with the endpoint they call.
            ...(SHOW_DEV_HOT_SEAT_BUTTONS
              ? [
                  {
                    key: "end-turn-with-logout",
                    icon: <FaPersonWalkingArrowRight />,
                    tooltip: battleMapOpen ? "End battle turn with logout" : "End turn with logout",
                    disabled: devSwitchDisabled,
                    onClick: onEndTurnAndSwitchPlayer,
                  },
                  {
                    key: "end-round-back-to-player",
                    icon: <GrPowerCycle />,
                    tooltip: battleMapOpen ? "End battle round, back to this player" : "End round, back to this player",
                    disabled: devSwitchDisabled || (battleMapOpen && !shownBattleTurn?.isYourTurn),
                    onClick: onEndRoundAndReturnToPlayer,
                  },
                ]
              : []),
          ],
        },
        // A ToolBar group renders its caption whether or not it holds buttons, so the group is left out rather than shown bare.
        ...(assetButtons.length > 0 ? [{ caption: "Resources", buttons: assetButtons }] : []),
        {
          caption: "Structures",
          buttons: [
            {
              key: "unit-design",
              icon: <FaChessKnight />,
              tooltip: "Unit Design",
              active: unitDesignActive,
              onClick: onToggleUnitDesign,
            },
            {
              key: "end-turn",
              icon: <GrCaretNext />,
              tooltip: "End Turn",
              // There is no turn to end without a game open, and the request would be refused for want of a game token.
              disabled: !gameOpen,
              onClick: onEndTurn,
            },
          ],
        },
        {
          // Departments/Advisors — see docs/design/departments-advisors.md. Military is the first of
          // several advisors expected to live in this group.
          caption: "Advisors",
          buttons: [
            {
              key: "domestic-advisor",
              icon: advisorIcon("/resources/other/greek-temple.svg"),
              tooltip: "Domestic Advisor",
              disabled: !gameOpen,
              active: domesticAdvisorActive,
              onClick: onToggleDomesticAdvisor,
            },
            {
              key: "science-advisor",
              icon: <GiMicroscope />,
              tooltip: "Science Advisor",
              disabled: !gameOpen,
              active: scienceAdvisorActive,
              onClick: onToggleScienceAdvisor,
            },
            {
              key: "military-advisor",
              icon: advisorIcon("/resources/other/guarded-tower.svg"),
              tooltip: "Military Advisor",
              disabled: !gameOpen,
              active: militaryAdvisorActive,
              onClick: onToggleMilitaryAdvisor,
            },
            {
              key: "foreign-advisor",
              icon: advisorIcon("/resources/other/throne-king.svg"),
              tooltip: "Foreign Advisor",
              disabled: !gameOpen,
              active: foreignAdvisorActive,
              onClick: onToggleForeignAdvisor,
            },
          ],
        },
      ];

      // Over the finished groups, so a button added later is covered too.
      return battleMapOpen ? groups.map((group) => ({ ...group, buttons: group.buttons.map(disableForBattleMap) })) : groups;
    },
    // onEndTurnAndSwitchPlayer, onEndRoundAndReturnToPlayer, devSwitchInProgress and shownBattleTurn: remove in F-18.
    [
      gameOpen,
      battleMapOpen,
      checkBattleVisionActive,
      onToggleCheckBattleVision,
      onOpenGame,
      onCloseGame,
      onClearVision,
      visionActive,
      onToggleVision,
      onOpenVisionSettings,
      // The tree and the toggle are both identity-stable (a frozen empty array or react-query's shared data, and an empty-dep callback), so only the
      // open code moves the groups array — once per open or close, which is what lets the pressed button re-render.
      assetMetaCategories,
      openAssetMetaCategoryCode,
      onToggleAssetPanel,
      unitDesignActive,
      onToggleUnitDesign,
      onEndTurn,
      militaryAdvisorActive,
      onToggleMilitaryAdvisor,
      scienceAdvisorActive,
      onToggleScienceAdvisor,
      domesticAdvisorActive,
      onToggleDomesticAdvisor,
      foreignAdvisorActive,
      onToggleForeignAdvisor,
      onEndTurnAndSwitchPlayer,
      onEndRoundAndReturnToPlayer,
      devSwitchInProgress,
      shownBattleTurn,
      accountHeader,
      accountGroup,
    ],
  );
}
