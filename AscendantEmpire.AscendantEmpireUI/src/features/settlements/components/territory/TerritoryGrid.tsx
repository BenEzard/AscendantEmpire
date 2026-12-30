import { useMemo } from "react";

import BorderStrokeLayer from "@/components/map/BorderStrokeLayer";
import MapResourceIcon from "@/components/map/MapResourceIcon";
import RiverStrokeLayer from "@/components/map/RiverStrokeLayer";
import Tooltip from "@/components/ui/Tooltip";
import { nameOfPeople } from "@/features/game/unknownPeople";
import type { KnownStructure } from "@/features/intelligence/api/intelligenceApi";
import type { ObservedForceDto } from "@/features/map/api/playerCampaignMapApi";
import ForceHealthBar from "@/features/map/components/ForceHealthBar";
import { iconMap } from "@/features/map/components/mapEditorIcons";
import type { PlayerMapResource } from "@/features/map/api/playerMapResourceApi";
import { structureImageSrc } from "@/features/map/util/structureImages";
import type { SettlementTerritory, TerritoryTile } from "@/features/settlements/api/settlementTerritoryApi";
import type { Biome } from "@/types/map/Biome";
import type { Geography } from "@/types/map/Geography";
import { pickTextColorOnBg } from "@/util/color";

import { isPickableTile, type ExpansionPick } from "./expansionOrder";
import { layoutTerritory, territoryBoundaryStrokes, territoryRiverStrokes } from "./territoryLayout";
import { describeTile } from "./tileDescription";

export const TERRITORY_TILE_SIZE_PX = 88;

/** Ground the player has never explored, drawn as solid fog like the campaign map's. */
const UNEXPLORED_COLOUR = "#1e293b";

/** The boundary's colour when the player's faction colour is not known. */
const FALLBACK_BOUNDARY_COLOUR = "#facc15";

export interface TerritoryGridProps {
  territory: SettlementTerritory;
  biomes: readonly Biome[];
  geographies: readonly Geography[];
  /** Every map resource the player has discovered, across the whole map. Picked out here by world coordinate. */
  mapResources?: readonly PlayerMapResource[];
  /** Every structure the player remembers. Drawn only on explored ring tiles out of sight, where nothing live contradicts them. */
  knownStructures?: readonly KnownStructure[];
  structureCodeByStructureId?: ReadonlyMap<number, string>;
  /** Other players' forces in sight, by their tile's `"x,y"`. One on a territory tile occupies it. */
  enemyForceByTileKey?: ReadonlyMap<string, ObservedForceDto>;
  unitImageSrcByUnitTemplateId?: ReadonlyMap<number, string>;
  playerId: number | null;
  factionColourByPlayerId?: ReadonlyMap<number, string>;
  /** Names a rival's tile in its tooltip. One missing is a people the player has not met. */
  factionNameByPlayerId?: ReadonlyMap<number, string>;
  tileSizePx?: number;
  /** Told the tile the mouse moves onto, and null as it leaves one. */
  onTileHover?: (tile: TerritoryTile | null) => void;
  /** Whether hovering a tile shows its description. On unless said otherwise. */
  showTileTooltips?: boolean;
  /** Told the tile clicked. Set only when the grid should take clicks, and then only the settlement's territory takes them, bar the settlement's own tile. */
  onTileClick?: (tile: TerritoryTile) => void;
  /** The tile to highlight, by its `"x,y"`. */
  selectedTileKey?: string | null;
  /** What to mark in the middle of a tile, by the tile's `"x,y"`: the player's number, a ring for one the game chose, or a cross for one never worked. */
  pickByTileKey?: ReadonlyMap<string, ExpansionPick>;
  /** Whether each tile shows its world coordinates in its bottom-left corner. */
  showCoordinates?: boolean;
}

/**
 * A small map of one settlement's territory and the ring of tiles around it, drawn as tile boxes with rivers and the settlement's boundary laid over them.
 *
 * Deliberately its own component rather than the campaign map's: it lays tiles out by their offset from the settlement, not by world position, so an irregular
 * territory or one straddling a wrapping edge draws in one piece, and it shows yields on every tile rather than only the inspected one.
 */
export default function TerritoryGrid({
  territory,
  biomes,
  geographies,
  mapResources = [],
  knownStructures = [],
  structureCodeByStructureId,
  enemyForceByTileKey,
  unitImageSrcByUnitTemplateId,
  playerId,
  factionColourByPlayerId,
  factionNameByPlayerId,
  tileSizePx = TERRITORY_TILE_SIZE_PX,
  onTileHover,
  showTileTooltips = true,
  onTileClick,
  selectedTileKey = null,
  pickByTileKey,
  showCoordinates = false,
}: TerritoryGridProps) {
  const layout = useMemo(() => layoutTerritory(territory.tiles), [territory.tiles]);

  const boundaryColour = (playerId != null ? factionColourByPlayerId?.get(playerId) : undefined) ?? FALLBACK_BOUNDARY_COLOUR;

  const riverStrokes = useMemo(() => territoryRiverStrokes(territory.tiles, layout, tileSizePx), [territory.tiles, layout, tileSizePx]);
  const boundaryStrokes = useMemo(
    () => territoryBoundaryStrokes(territory.tiles, layout, tileSizePx, boundaryColour),
    [territory.tiles, layout, tileSizePx, boundaryColour],
  );

  const biomeByType = useMemo(() => new Map(biomes.map((biome) => [biome.biomeType, biome])), [biomes]);
  const geographyByType = useMemo(() => new Map(geographies.map((geography) => [geography.campaignMapGeographyType, geography])), [geographies]);

  const mapResourcesByCoord = useMemo(() => {
    const grouped = new Map<string, PlayerMapResource[]>();

    for (const resource of mapResources) {
      const key = `${resource.x},${resource.y}`;
      grouped.set(key, [...(grouped.get(key) ?? []), resource]);
    }

    return grouped;
  }, [mapResources]);

  const knownStructuresByCoord = useMemo(() => {
    const grouped = new Map<string, KnownStructure[]>();

    for (const known of knownStructures) {
      if (known.status !== "Standing") {
        continue;
      }

      const key = `${known.location.x},${known.location.y}`;
      grouped.set(key, [...(grouped.get(key) ?? []), known]);
    }

    return grouped;
  }, [knownStructures]);

  const widthPx = layout.columns * tileSizePx;
  const heightPx = layout.rows * tileSizePx;

  return (
    <div className="relative" style={{ width: widthPx, height: heightPx }} data-testid="territory-grid">
      {territory.tiles.map((tile) => {
        const enemyForce = enemyForceByTileKey?.get(`${tile.x},${tile.y}`);

        return (
        <TerritoryTileBox
          key={`${tile.offsetX},${tile.offsetY}`}
          tile={tile}
          isOccupied={tile.isOccupied || (tile.isTerritory && enemyForce != null)}
          enemyForce={enemyForce}
          left={layout.cellOf(tile).column * tileSizePx}
          top={layout.cellOf(tile).row * tileSizePx}
          sizePx={tileSizePx}
          biome={tile.biomeType != null ? biomeByType.get(tile.biomeType) : undefined}
          geography={tile.geographyType != null ? geographyByType.get(tile.geographyType) : undefined}
          mapResources={tile.isExplored ? mapResourcesByCoord.get(`${tile.x},${tile.y}`) : undefined}
          knownStructures={tile.isExplored && !tile.isObserved && !tile.isTerritory ? knownStructuresByCoord.get(`${tile.x},${tile.y}`) : undefined}
          structureCodeByStructureId={structureCodeByStructureId}
          enemyUnitImageSrc={enemyForce != null ? unitImageSrcByUnitTemplateId?.get(enemyForce.unitTemplateId) : undefined}
          playerId={playerId}
          holderColour={tile.ownerPlayerId != null ? factionColourByPlayerId?.get(tile.ownerPlayerId) : undefined}
          holderName={tile.ownerPlayerId != null ? nameOfPeople(tile.ownerPlayerId, factionNameByPlayerId) : undefined}
          onHover={onTileHover}
          showTooltip={showTileTooltips}
          onClick={onTileClick != null && isPickableTile(tile) ? onTileClick : undefined}
          isSelected={selectedTileKey === `${tile.x},${tile.y}`}
          pick={pickByTileKey?.get(`${tile.x},${tile.y}`)}
          showCoordinates={showCoordinates}
        />
        );
      })}
      <RiverStrokeLayer strokes={riverStrokes} widthPx={widthPx} heightPx={heightPx} testId="territory-rivers" />
      <BorderStrokeLayer strokes={boundaryStrokes} widthPx={widthPx} heightPx={heightPx} testId="territory-boundary" />
    </div>
  );
}

interface TerritoryTileBoxProps {
  tile: TerritoryTile;
  isOccupied: boolean;
  enemyForce: ObservedForceDto | undefined;
  left: number;
  top: number;
  sizePx: number;
  biome: Biome | undefined;
  geography: Geography | undefined;
  mapResources: readonly PlayerMapResource[] | undefined;
  knownStructures: readonly KnownStructure[] | undefined;
  structureCodeByStructureId: ReadonlyMap<number, string> | undefined;
  /** The unit art of another player's force standing on the tile in sight, if any. */
  enemyUnitImageSrc: string | undefined;
  playerId: number | null;
  holderColour: string | undefined;
  holderName: string | undefined;
  onHover: ((tile: TerritoryTile | null) => void) | undefined;
  showTooltip: boolean;
  onClick: ((tile: TerritoryTile) => void) | undefined;
  isSelected: boolean;
  pick: ExpansionPick | undefined;
  showCoordinates: boolean;
}

/** The mark in a tile's middle: a solid number, a dashed ring where the game chose it, or a cross where it is never worked. */
function PickMark({ pick }: { pick: ExpansionPick }) {
  const shape = "flex h-7 min-w-7 items-center justify-center rounded-full px-1.5 text-base font-bold";

  switch (pick.selection) {
    case "Player":
      return (
        <span className={`${shape} bg-black/70 text-white`} data-testid="territory-tile-number">
          {pick.number}
        </span>
      );
    case "Auto":
      return <span className={`${shape} border-2 border-dashed border-white bg-black/30`} data-testid="territory-tile-auto" />;
    case "Excluded":
      return (
        <span className={`${shape} bg-black/70 text-red-400`} data-testid="territory-tile-excluded">
          ✕
        </span>
      );
  }
}

/** Names a tile's button for assistive tech, which cannot see the mark. */
function tileButtonLabel(tile: TerritoryTile, pick: ExpansionPick | undefined): string {
  const mark = pick == null ? "" : pick.selection === "Player" ? `, number ${pick.number}` : pick.selection === "Auto" ? ", Auto" : ", not used";

  return `Tile ${tile.x}, ${tile.y}${mark}`;
}

function TerritoryTileBox({
  tile,
  isOccupied,
  enemyForce,
  left,
  top,
  sizePx,
  biome,
  geography,
  mapResources,
  knownStructures,
  structureCodeByStructureId,
  enemyUnitImageSrc,
  playerId,
  holderColour,
  holderName,
  onHover,
  showTooltip,
  onClick,
  isSelected,
  pick,
  showCoordinates,
}: TerritoryTileBoxProps) {
  const background = tile.isExplored ? (biome?.mapEditorHtmlColor ?? UNEXPLORED_COLOUR) : UNEXPLORED_COLOUR;
  const textColour = pickTextColorOnBg(background);
  const GeographyIcon = geography?.mapEditorIcon != null ? iconMap[geography.mapEditorIcon] : undefined;
  const isRivals = tile.ownerPlayerId != null && tile.ownerPlayerId !== playerId;

  const liveStructure = tile.structures.find((structure) => structureImageSrc(structure.structureCode) != null);
  const rememberedCode = knownStructures
    ?.map((known) => (known.structureId != null ? structureCodeByStructureId?.get(known.structureId) : undefined))
    .find((code) => structureImageSrc(code) != null);

  const drawnResources = (mapResources ?? []).filter((resource) => resource.iconPath != null).sort((a, b) => a.slot - b.slot);

  const title = describeTile({
    tile,
    biomeName: biome?.name,
    geographyName: geography?.name,
    mapResources: mapResources ?? [],
    isOccupied,
    hasEnemyForce: enemyForce != null,
    rivalName: isRivals ? holderName : undefined,
    rememberedStructureCode: rememberedCode,
  }).join("\n");

  return (
    <div
      className="absolute overflow-hidden"
      style={{ left, top, width: sizePx, height: sizePx, background, color: textColour }}
      data-testid="territory-tile"
      data-offset={`${tile.offsetX},${tile.offsetY}`}
      data-territory={tile.isTerritory}
      data-explored={tile.isExplored}
      onMouseEnter={() => onHover?.(tile)}
      onMouseLeave={() => onHover?.(null)}>
      <Tooltip content={showTooltip ? title : undefined} className="absolute inset-0">
      {/* Ring tiles are dimmed so the territory reads first, and dimmed further where out of sight. */}
      {!tile.isTerritory ? <div className={`absolute inset-0 ${tile.isObserved ? "bg-black/20" : "bg-black/40"}`} aria-hidden /> : null}
      {isRivals ? (
        <div
          className="absolute inset-0 opacity-40"
          style={{ background: `repeating-linear-gradient(45deg, ${holderColour ?? "#ef4444"} 0 4px, transparent 4px 10px)` }}
          data-testid="territory-rival-hatch"
          aria-hidden
        />
      ) : null}
      {isOccupied ? <div className="absolute inset-0 bg-red-600/35" data-testid="territory-occupied-wash" aria-hidden /> : null}
      {tile.isExplored ? (
        <div className="relative flex h-full w-full flex-col p-1">
          {GeographyIcon != null ? <GeographyIcon aria-hidden className="h-3 w-3" /> : null}
          <div className="flex flex-1 items-center justify-center">
            {liveStructure != null ? (
              <img src={structureImageSrc(liveStructure.structureCode)} alt="" className="h-8 w-8 object-contain" />
            ) : rememberedCode != null ? (
              <img src={structureImageSrc(rememberedCode)} alt="" className="h-8 w-8 object-contain opacity-50" data-testid="territory-remembered-structure" />
            ) : null}
          </div>
        </div>
      ) : null}
      {/* The campaign map's resource corner and icon size, so a resource reads the same in both places. */}
      {tile.isExplored && drawnResources.length > 0 ? (
        <span className="tile-map-resources" aria-hidden>
          {drawnResources.map((resource) => (
            <MapResourceIcon key={resource.slot} iconPath={resource.iconPath} size={Math.round(sizePx * 0.36)} />
          ))}
        </span>
      ) : null}
      {enemyForce != null && enemyUnitImageSrc != null ? (
        <div className="absolute inset-0 flex items-center justify-center">
          <div className="flex flex-col items-center gap-0.5" style={{ width: Math.round(sizePx * 0.6) }} data-testid="territory-enemy-force">
            <ForceHealthBar healthy={enemyForce.healthyTroops} injured={enemyForce.injuredTroops} initialStrength={enemyForce.initialStrength} />
            <img
              src={enemyUnitImageSrc}
              alt=""
              className="object-contain"
              style={{ width: Math.round(sizePx * 0.6), height: Math.round(sizePx * 0.6) }}
              data-testid="territory-enemy-unit"
            />
          </div>
        </div>
      ) : null}
      </Tooltip>
      {pick != null ? (
        <div className="pointer-events-none absolute inset-0 flex items-center justify-center">
          <PickMark pick={pick} />
        </div>
      ) : null}
      {showCoordinates ? (
        <span className="pointer-events-none absolute bottom-px left-px z-[2] rounded-sm bg-black/60 px-0.5 text-[9px] leading-tight text-white" data-testid="territory-tile-coordinates">
          {tile.x}, {tile.y}
        </span>
      ) : null}
      {/* Over the dimming rather than under it, which would darken the tile to the line's own shade; dark and light together so it reads on any biome. */}
      <div
        className="pointer-events-none absolute inset-0 border border-black/30 shadow-[inset_0_0_0_1px_rgba(255,255,255,0.15)]"
        data-testid="territory-tile-outline"
        aria-hidden
      />
      {/* Laid over the tile rather than wrapping it, since a button may not hold the tile's block content. */}
      {onClick != null ? (
        <button
          type="button"
          className={`absolute inset-0 z-[3] cursor-pointer focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-sky-300 ${isSelected ? "border-4 border-amber-300" : ""}`}
          aria-label={tileButtonLabel(tile, pick)}
          aria-pressed={isSelected}
          onClick={() => onClick(tile)}
        />
      ) : null}
    </div>
  );
}
