import type { BattleMapStep, PlayerBattleMapTile } from "@/features/game/api/playerBattleMapApi";
import { formatMovementPoints } from "@/features/game/util/formatMovementPoints";

export interface BattleTileToolbarProps {
  /** The selected Force's own tile or one beside it, or null to draw nothing. */
  tile: PlayerBattleMapTile | null;
  /** The ground's name, once the biomes have loaded. */
  groundName: string | undefined;
  /** What stepping there would mean for the selected Force. Undefined for the tile it stands on. */
  step: BattleMapStep | undefined;
}

/** A tile's ground and height and, beside the selected Force, what a step there costs or why it cannot be taken. */
export default function BattleTileToolbar({ tile, groundName, step }: BattleTileToolbarProps) {
  if (tile == null) {
    return null;
  }

  if (tile.battleMapBiomeTypeId == null) {
    return (
      <div className="tile-toolbar" role="group" aria-label="Selected tile">
        Unexplored
      </div>
    );
  }

  return (
    <div className="tile-toolbar" role="group" aria-label="Selected tile">
      <span className="tile-toolbar__heading">
        <span className="tile-toolbar__terrain">{groundName ?? "(unknown biome)"}</span>
        <span className="tile-toolbar__coordinates">
          ({tile.x}, {tile.y})
        </span>
      </span>
      <span>Height {tile.altitudeLevel}</span>
      {step?.cost != null && <span>Costs {formatMovementPoints(step.cost)} MP</span>}
      {step?.refusals.map((refusal) => (
        <span key={refusal} className={step.isBlocked ? "text-red-700" : "text-amber-700"}>
          {refusal}
        </span>
      ))}
    </div>
  );
}
