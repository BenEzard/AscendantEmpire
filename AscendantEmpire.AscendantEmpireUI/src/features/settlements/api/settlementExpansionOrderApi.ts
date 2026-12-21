import { http } from "@/api/http";

/** How fully a numbered tile was staffed at the last harvest: no workers, fewer than its labour requirement, or the whole requirement. */
export type ExpansionStatus = "Planned" | "PartiallyHarvested" | "Harvested";

/** One numbered tile of a settlement's expansion order, by world coordinates. */
export interface ExpansionTile {
  x: number;
  y: number;
  order: number;
  status: ExpansionStatus;
}

/** The order a settlement expands into its territory: its own tile first, then each pick. */
export interface SettlementExpansionOrder {
  settlementId: number;
  tiles: ExpansionTile[];
}

/** A tile of the order as it is sent: coordinates only, since the numbers follow from the order and the status is the server's to keep. */
export interface ExpansionTileCoord {
  x: number;
  y: number;
}

interface SettlementExpansionOrderWireDto {
  settlementId?: number;
  tiles?: Partial<ExpansionTile>[];
}

function normalize(data: SettlementExpansionOrderWireDto, settlementId: number): SettlementExpansionOrder {
  return {
    settlementId: data.settlementId ?? settlementId,
    tiles: (data.tiles ?? []).map((tile) => ({
      x: tile.x ?? 0,
      y: tile.y ?? 0,
      order: tile.order ?? 0,
      status: tile.status ?? "Planned",
    })),
  };
}

/** One of the player's settlements' expansion order. The game and player come from the game token. */
export async function getSettlementExpansionOrder(settlementId: number): Promise<SettlementExpansionOrder> {
  const { data } = await http.get<SettlementExpansionOrderWireDto>(`/settlements/${settlementId}/expansion-order`);

  return normalize(data, settlementId);
}

/** Replaces the tiles after the settlement's own tile, and returns the order as saved. */
export async function updateSettlementExpansionOrder(settlementId: number, tiles: ExpansionTileCoord[]): Promise<SettlementExpansionOrder> {
  const { data } = await http.put<SettlementExpansionOrderWireDto>(`/settlements/${settlementId}/expansion-order`, { tiles });

  return normalize(data, settlementId);
}
