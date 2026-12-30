import { http } from "@/api/http";

/** How fully a numbered tile was staffed at the last harvest: no workers, fewer than its labour requirement, or the whole requirement. */
export type ExpansionStatus = "Planned" | "PartiallyHarvested" | "Harvested";

/** Who chose a tile: the player, the game, or the player barring the game from it. */
export type TileSelection = "Player" | "Auto" | "Excluded";

/** One tile of a settlement's expansion order, by world coordinates. */
export interface ExpansionTile {
  x: number;
  y: number;
  /** Null for an excluded tile. */
  order: number | null;
  status: ExpansionStatus;
  selection: TileSelection;
}

/** The order a settlement expands into its territory: its own tile first, then the player's, the game's and the excluded ones. */
export interface SettlementExpansionOrder {
  settlementId: number;
  /** The workers the last harvest found no tile for. */
  spareWorkers: number;
  tiles: ExpansionTile[];
}

/** What a save sends: the player's tiles in order, and those never to be worked. A tile in neither is left to the game. */
export interface ExpansionOrderUpdate {
  tiles: ExpansionTileCoord[];
  excludedTiles: ExpansionTileCoord[];
}

/** A tile of the order as it is sent: coordinates only, since the numbers follow from the order and the status is the server's to keep. */
export interface ExpansionTileCoord {
  x: number;
  y: number;
}

interface SettlementExpansionOrderWireDto {
  settlementId?: number;
  spareWorkers?: number;
  tiles?: Partial<ExpansionTile>[];
}

function normalize(data: SettlementExpansionOrderWireDto, settlementId: number): SettlementExpansionOrder {
  return {
    settlementId: data.settlementId ?? settlementId,
    spareWorkers: data.spareWorkers ?? 0,
    tiles: (data.tiles ?? []).map((tile) => ({
      x: tile.x ?? 0,
      y: tile.y ?? 0,
      order: tile.order ?? null,
      status: tile.status ?? "Planned",
      selection: tile.selection ?? "Player",
    })),
  };
}

/** One of the player's settlements' expansion order. The game and player come from the game token. */
export async function getSettlementExpansionOrder(settlementId: number): Promise<SettlementExpansionOrder> {
  const { data } = await http.get<SettlementExpansionOrderWireDto>(`/settlements/${settlementId}/expansion-order`);

  return normalize(data, settlementId);
}

/** Replaces the player's choices for the tiles after the settlement's own tile, and returns the order as saved. */
export async function updateSettlementExpansionOrder(settlementId: number, update: ExpansionOrderUpdate): Promise<SettlementExpansionOrder> {
  const { data } = await http.put<SettlementExpansionOrderWireDto>(`/settlements/${settlementId}/expansion-order`, update);

  return normalize(data, settlementId);
}
