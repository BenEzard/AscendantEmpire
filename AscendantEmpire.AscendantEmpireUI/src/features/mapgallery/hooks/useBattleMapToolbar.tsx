import { FaArrowLeft, FaDice, FaHashtag, FaList, FaPlay } from "react-icons/fa6";

import { WholeNumberSlider, errorClass } from "@/components/ui";
import type { ToolBarGroup } from "@/components/ui/toolbar/Toolbar";
import type { NewGameSettings } from "@/features/matchmaker/api/gameSettingsApi";
import type { BattleMapChoice } from "../types/BattleMapTypes";

type Args = {
  /** What the seed and size controls show, which is not generated until asked for. */
  draft: BattleMapChoice;
  setDraft: (draft: BattleMapChoice) => void;
  isSeedInvalid: boolean;
  /** Null until the server's limits arrive. */
  sizeLimits: NewGameSettings["battleMapSettings"] | null;
  onGenerate: () => void;
  onRandom: () => void;

  showNumbers: boolean;
  setShowNumbers: (show: boolean) => void;
  showLegend: boolean;
  setShowLegend: (show: boolean) => void;

  onClose: () => void;
};

/** The toolbar shown while a Battle Map is open in the Map Editor. */
export function useBattleMapToolbar(args: Args): ToolBarGroup[] {
  const { draft, setDraft, isSeedInvalid, sizeLimits, onGenerate, onRandom, showNumbers, setShowNumbers, showLegend, setShowLegend, onClose } = args;

  return [
    {
      caption: "Map",
      buttons: [{ key: "campaign-map", icon: <FaArrowLeft />, tooltip: "Campaign Map", onClick: onClose }],
    },
    {
      caption: "Terrain",
      buttons: [
        {
          key: "seed",
          render: () => (
            <label className="mr-1 flex items-center gap-2 text-sm text-slate-700">
              Seed
              <input
                className={`${errorClass(isSeedInvalid)} bg-white`}
                size={20}
                value={draft.seed}
                onChange={(event) => setDraft({ ...draft, seed: event.target.value })}
                onKeyDown={(event) => {
                  if (event.key === "Enter") {
                    onGenerate();
                  }
                }}
              />
            </label>
          ),
        },
        { key: "random", icon: <FaDice />, tooltip: "Random", onClick: onRandom },
        {
          key: "size",
          render: () => (
            <div className="mx-3 flex w-64 items-center gap-2 text-sm text-slate-700">
              Size
              {sizeLimits == null ? (
                <span>{draft.size} tiles</span>
              ) : (
                <WholeNumberSlider
                  value={draft.size}
                  min={sizeLimits.minimumBattleMapSize}
                  max={sizeLimits.maximumBattleMapSize}
                  step={sizeLimits.battleMapSizeIncrement}
                  unitLabel="tiles"
                  ariaLabel="Size"
                  onChange={(size) => setDraft({ ...draft, size })}
                />
              )}
            </div>
          ),
        },
        { key: "generate", icon: <FaPlay />, tooltip: "Generate", onClick: onGenerate },
      ],
    },
    {
      caption: "Display",
      buttons: [
        {
          key: "height-numbers",
          icon: <FaHashtag />,
          tooltip: "Height numbers",
          active: showNumbers,
          onClick: () => setShowNumbers(!showNumbers),
        },
        {
          key: "legend",
          icon: <FaList />,
          tooltip: "Legend",
          active: showLegend,
          onClick: () => setShowLegend(!showLegend),
        },
      ],
    },
  ];
}
