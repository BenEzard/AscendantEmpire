import Tooltip from "@/components/ui/Tooltip";
import { GiHighGrass } from "react-icons/gi";
import appleIconUrl from "@/assets/icons/apple_20px.png";
import MapResourceIcon from "@/components/map/MapResourceIcon";
import AssetIconImage from "@/components/assets/AssetIconImage";
import type { TileSustenance } from "@/features/map/api/tileSustenanceApi";
import type { TileMapResourceMarker } from "@/features/map/components/TileTypes";
import { describeMapResource, drawableAssetAmounts } from "@/features/map/util/mapResourceMarkers";
import { describeEstimatedAmount, formatCompactAmount, formatEstimatedAmount } from "@/util/number";
import { SUPPORT_LEVEL_LABELS, tileSupportLevelClass } from "./tileSupportLevelClass";

export interface TileToolbarTile {
  x: number;
  y: number;

  /**
   * The tile's terrain, already named ("Grassland, Hills", or "Unknown" for ground the player has never seen). Resolved by
   * the caller, which holds the biome and geography lookups — the bar only draws what it is given.
   */
  terrainLabel: string;

  /**
   * What the player could feed on here, or null when there is nothing to show — the tile is out of sight, or the values have
   * not arrived yet. Nothing is drawn for a tile that is not observed, even if the caller passes one.
   */
  sustenance?: TileSustenance | null;

  /**
   * The MapResources the player has discovered here, in slot order, or omitted for a tile with none.
   *
   * Unlike the sustenance above, these are drawn whether or not the tile is watched: a discovered patch stays on the player's map. Each carries its own
   * estimate, which is absent off live sight, so the bar never has to ask about sight itself.
   */
  mapResources?: readonly TileMapResourceMarker[];
}

/** A figure the player reads, tilded when it is fuzzed. */
function formatAmount(value: number, isEstimated: boolean): string {
  return isEstimated ? formatEstimatedAmount(value) : formatCompactAmount(value);
}

/** The same figure said aloud, the tilde being a glyph a screen reader either skips or spells out. */
function describeAmount(value: number, isEstimated: boolean): string {
  return isEstimated ? describeEstimatedAmount(value) : formatCompactAmount(value);
}

// The Generic Log, Generic Rock and Bone catalogue images, as the Resource toolbar draws them.
const GENERIC_LOG_ICON_PATH = "/resources/wood/pine-log_40px.png";
const GENERIC_ROCK_ICON_PATH = "/resources/stone/generic-rock-pile_40px.png";
const BONE_ICON_PATH = "/resources/other/fishbone.svg";

interface MaterialFigure {
  name: string;
  iconPath: string;
  amount: number | null;
}

export interface TileToolbarProps {
  /** The tile the player last clicked, or null when there is nothing to describe (renders nothing). */
  tile: TileToolbarTile | null;
  /** Opens the tile's battle map. Omitted for a tile with none the player can view. */
  onViewBattleMap?: () => void;
}

/**
 * Describes the tile the player last clicked: its coordinates, its terrain and, when it is in sight, the food and materials it yields them.
 * Docked to the left of the force selection bar, replacing the toast a tile click used to raise — a toast vanished before the
 * player had finished reasoning about the tile, where this stays up until another tile is clicked.
 *
 * Laid out as lines, most useful first: the terrain ("Grassland, Hills"), then the sustenance, then the MapResources found here, then the coordinates. A
 * line with nothing to show is simply absent, so the bar shrinks rather than leaving a gap.
 *
 * The sustenance line carries at most two figures: the apple, which is how many individuals everything on this tile feeds for a turn, and fodder, which is
 * kept apart from it because it feeds their animals rather than them. The apple is in individuals rather than amounts because the assets behind it are
 * priced apart — a thousand berries feed fewer than a thousand of game — so a sum of amounts would add unlike things. Hovering it names the sources behind
 * the total in the same unit, so the parts add up to the figure: "Forage (400) + Hunt (12) + Berries (~359)".
 *
 * Wood, Stone and Bone follow the food as a group of their own, one icon and figure each, leaving out any the biome does not have.
 *
 * On managed land every figure is the per-round yield; on wild land a food figure is what remains after anyone's feeding, and a material figure what the tile
 * would yield once managed, nothing taking materials from wild land. The tooltips and spoken labels name the land and say which ("Managed land: Fodder 100
 * (per round)", "Wild land: Fodder 100 (remaining)", "Wild land: Wood 4 (if managed)"), since the same number means something different on each.
 *
 * A figure drawn from a MapResource estimate is marked with a tilde, the apple's total included as soon as a patch is any part of it. The tilde is for the
 * eye; a screen reader is told "about" in words instead.
 *
 * The MapResource line carries one item per resource discovered here, in slot order: its icon with this player's estimate beneath it, and its name in place
 * of the icon for a type the biome already says. The estimate is absent whenever the server gave none — the tile is out of sight, or the resource holds its
 * quantity in layers to survey — rather than shown as a 0. Unlike the sustenance above, the line is drawn whether or not the tile is watched: a discovered
 * patch stays on the player's map. A patch appears twice over, here and inside the apple's tooltip, saying two different things: how much of it is there,
 * and how long it would feed the forces standing on it.
 *
 * A distribution is the exception: it draws one item per asset it holds — the woods in a forest, each with its own icon and estimate — in place of an item
 * for itself, since which woods are in it is the useful fact and a total would add oak to ebony. It falls back to its own item where it has no asset worth
 * drawing: off live sight, where the server sends no amounts at all, and where every asset is too small to read as a figure. So the number of items on this
 * line is not the number of resources on the tile.
 *
 * The background says whether the tile can feed the player's forces standing on it: green for two turns or more, yellow for one, red when it can't feed them
 * all, and dark red when nothing is left — dark red shows even with no forces on the tile. No level, no colour.
 *
 * A presenter, like its neighbours in the dock: it holds no state and makes no decisions.
 */
export default function TileToolbar({ tile, onViewBattleMap }: TileToolbarProps) {
  if (tile == null) {
    return null;
  }

  const sustenance = tile.sustenance?.isObserved ? tile.sustenance : null;

  // The server names and orders the sources, and prices each against the same food set, so the parts add up to the total it sends with them.
  const foodSources = sustenance?.foodSources ?? [];
  const hasFoodTotal = foodSources.length > 0 && sustenance?.individualsFed != null;

  // The server's own sum, not one added up from the parts: a figure rounded three times is not the figure it sends.
  const sustenanceAmount = hasFoodTotal ? formatAmount(sustenance!.individualsFed!, sustenance!.isTotalEstimated) : "";
  const sustenanceSpokenAmount = hasFoodTotal ? describeAmount(sustenance!.individualsFed!, sustenance!.isTotalEstimated) : "";

  // What the total is made of, named and added up the way the player would say it: "Forage (400) + Berries (~359)". Serves as the apple's tooltip, and is
  // folded into the item's label below for screen readers, which cannot hover it.
  const sustenanceBreakdownLabel = foodSources.map((source) => `${source.label} (${formatAmount(source.individualsFed, source.isEstimated)})`).join(" + ");

  // Nothing takes materials from wild land, so there they are what the tile would yield once managed rather than anything remaining.
  const landLabel = sustenance?.isManaged ? "Managed land" : "Wild land";
  const foodQualifier = sustenance?.isManaged ? "per round" : "remaining";
  const materialQualifier = sustenance?.isManaged ? "per round" : "if managed";
  const sustenanceTooltip = `${landLabel}: ${sustenanceBreakdownLabel} (${foodQualifier})`;

  // Fodder is not food for the player — it feeds their animals — so it keeps its own icon beside the apple rather than folding into the total.
  const fodderAmount = sustenance?.fodder == null ? null : formatCompactAmount(sustenance.fodder);
  const fodderLabel = `${landLabel}: Fodder ${fodderAmount} (${foodQualifier})`;

  const materials: MaterialFigure[] = [
    { name: "Wood", iconPath: GENERIC_LOG_ICON_PATH, amount: sustenance?.wood ?? null },
    { name: "Stone", iconPath: GENERIC_ROCK_ICON_PATH, amount: sustenance?.stone ?? null },
    { name: "Bone", iconPath: BONE_ICON_PATH, amount: sustenance?.bone ?? null },
  ].filter((material) => material.amount != null);

  // Not gated on sight, unlike everything above: a discovered patch stays on the player's map, and its own estimate is already absent off live sight.
  const mapResources = tile.mapResources ?? [];

  // Whether the tile can feed the forces on it colours the whole bar. Only honoured for an observed tile, like the amounts: a level discloses what is left.
  const supportLevel = sustenance?.supportLevel ?? null;
  const className = ["tile-toolbar", tileSupportLevelClass("tile-toolbar", supportLevel)].filter(Boolean).join(" ");

  return (
    // The level is named for screen readers through aria-description rather than a native title: a title would raise a browser tooltip on top of the
    // resource tooltips inside the bar.
    <div className={className} aria-label="Tile toolbar" aria-description={supportLevel == null ? undefined : SUPPORT_LEVEL_LABELS[supportLevel]}>
      <span className="tile-toolbar__terrain">{tile.terrainLabel}</span>
      {/* One line for every figure the tile offers, so the resources sit beside the food rather than under it. Absent when the tile offers none. */}
      {(hasFoodTotal || fodderAmount != null || materials.length > 0 || mapResources.length > 0) && (
        <span className="tile-toolbar__amounts">
          {(hasFoodTotal || fodderAmount != null) && (
            <span className="tile-toolbar__sustenance" aria-label="Sustenance available">
              {hasFoodTotal && (
                <span
                  className="tile-toolbar__sustenance-item"
                  aria-label={`Sustenance ${sustenanceSpokenAmount}, ${sustenanceTooltip}`}
                >
                  {/* One tooltip over the icon and its total together, exactly as fodder has: hovering either names the resources the total came from. */}
                  <Tooltip content={sustenanceTooltip} className="tile-toolbar__sustenance-stack">
                    {/* A bitmap rather than a react-icons glyph, so unlike its neighbour it keeps its own colours instead of taking the bar's text colour. */}
                    <img src={appleIconUrl} className="tile-toolbar__sustenance-icon" alt="" />
                    <span className="tile-toolbar__sustenance-amount">{sustenanceAmount}</span>
                  </Tooltip>
                </span>
              )}
              {fodderAmount != null && (
                <span className="tile-toolbar__sustenance-item" aria-label={fodderLabel}>
                  {/* Fodder is a single resource with nothing to break down, so its tooltip is just its name, amount and kind of figure. */}
                  <Tooltip content={fodderLabel} className="tile-toolbar__sustenance-stack">
                    <GiHighGrass className="tile-toolbar__sustenance-icon" aria-hidden="true" />
                    <span className="tile-toolbar__sustenance-amount">{fodderAmount}</span>
                  </Tooltip>
                </span>
              )}
            </span>
          )}
          {materials.length > 0 && (
            <span className="tile-toolbar__materials" aria-label="Materials available">
              {materials.map((material) => {
                const amount = formatCompactAmount(material.amount!);
                const label = `${landLabel}: ${material.name} ${amount} (${materialQualifier})`;

                return (
                  <span key={material.name} className="tile-toolbar__sustenance-item" aria-label={label}>
                    <Tooltip content={label} className="tile-toolbar__sustenance-stack">
                      <AssetIconImage iconPath={material.iconPath} size={21} />
                      <span className="tile-toolbar__sustenance-amount">{amount}</span>
                    </Tooltip>
                  </span>
                );
              })}
            </span>
          )}
          {mapResources.length > 0 && (
            <span className="tile-toolbar__map-resources" aria-label="MapResources found here">
              {mapResources.map((marker) => {
                // A Distribution's woods stand in for the patch itself. Absent off live sight, and for a patch whose every asset is too small to read as a
                // figure, which both fall through to the single item below.
                const assetAmounts = drawableAssetAmounts(marker);

                if (assetAmounts.length > 0) {
                  return assetAmounts.map((assetAmount) => {
                    // Named with the patch it came from, which the line itself cannot say: two distributions on one tile would otherwise be one run of woods.
                    const assetLabel = `${marker.name}: ${assetAmount.name} (${formatEstimatedAmount(assetAmount.estimatedAmount)})`;

                    return (
                      <span key={`${marker.slot}-${assetAmount.assetId}`} className="tile-toolbar__map-resource-item" aria-label={assetLabel}>
                        <Tooltip content={assetLabel} className="tile-toolbar__sustenance-stack">
                          <AssetIconImage iconPath={assetAmount.iconPath} size={21} />
                          <span className="tile-toolbar__sustenance-amount">{formatEstimatedAmount(assetAmount.estimatedAmount)}</span>
                        </Tooltip>
                      </span>
                    );
                  });
                }

                // Named with its estimate for the tooltip, and for screen readers, which cannot hover one.
                const label = describeMapResource(marker);

                return (
                  <span key={marker.slot} className="tile-toolbar__map-resource-item" aria-label={label}>
                    <Tooltip content={label} className="tile-toolbar__sustenance-stack">
                      {marker.iconPath == null ? (
                        // A type the biome already says carries no icon of its own, so the bar names it rather than leaving the player a gap to interpret.
                        <span className="tile-toolbar__map-resource-name">{marker.name}</span>
                      ) : (
                        <MapResourceIcon iconPath={marker.iconPath} size={21} />
                      )}
                      {/* Absent, never a 0 or a dash: a patch whose size the player cannot make out is not a patch that has been stripped bare. */}
                      {marker.estimatedQuantity != null && (
                        <span className="tile-toolbar__sustenance-amount">{formatEstimatedAmount(marker.estimatedQuantity)}</span>
                      )}
                    </Tooltip>
                  </span>
                );
              })}
            </span>
          )}
        </span>
      )}
      <span className="tile-toolbar__coordinates">
        ({tile.x}, {tile.y})
      </span>
      {onViewBattleMap && (
        <button type="button" className="tile-toolbar__battle-map" onClick={onViewBattleMap}>
          View Battle Map
        </button>
      )}
    </div>
  );
}
