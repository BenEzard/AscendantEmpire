// API service for the Domestic Advisor's per-player edicts. The game token carries the player, so nothing player-scoped is sent; enums round-trip as their
// string names.

import { http } from "@/api/http";

/** The share of its food requirement a group is fed (mirrors the C# Ration enum by name). */
export type Ration = "Quarter" | "Half" | "ThreeQuarters" | "Full" | "Generous";

/** Every ration step, smallest first, with the label the picker shows. */
export const RATION_OPTIONS: readonly { value: Ration; label: string }[] = [
  { value: "Quarter", label: "×0.25" },
  { value: "Half", label: "×0.5" },
  { value: "ThreeQuarters", label: "×0.75" },
  { value: "Full", label: "×1" },
  { value: "Generous", label: "×1.25" },
];

/** One kind of the people a player holds and the ration it is fed (mirrors PopulationRationView). */
export interface PopulationRation {
  assetId: number;
  assetName: string;
  nationalityPlayerId: number;
  nationalityName: string;
  isCivilians: boolean;
  ration: Ration;
}

/** The calling player's edicts (mirrors GetEdictsResult). */
export interface Edicts {
  forceRation: Ration;
  populations: PopulationRation[];
}

/** One group's ration in a save (mirrors SavePopulationRationDto). */
export interface SavePopulationRation {
  assetId: number;
  nationalityPlayerId: number;
  ration: Ration;
}

/** A save of the calling player's edicts (mirrors SaveEdictsDto). */
export interface SaveEdicts {
  forceRation: Ration;
  populations: SavePopulationRation[];
}

/** Get the calling player's edicts. */
export async function getEdicts(): Promise<Edicts> {
  const { data } = await http.get<Edicts>("/domestic/edicts");
  return data;
}

/** Save the calling player's edicts; refused whole with the server's reasons if any ration or group is invalid. */
export async function saveEdicts(edicts: SaveEdicts): Promise<void> {
  await http.put("/domestic/edicts", edicts);
}
