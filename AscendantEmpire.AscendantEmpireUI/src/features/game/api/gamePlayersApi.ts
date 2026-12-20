import { http } from "@/api/http";

/** The API's `PlayerStatus` member names. */
export type GamePlayerStatus = "PendingAddition" | "Active" | "ExcludedDueToInactivity" | "Eliminated" | "Winner" | "Banned";

/**
 * The player themselves, or somebody they have met.
 *
 * Used to name whose force an intelligence report is about, to show the ruler whose turn is open, and to introduce a people at first contact.
 */
export type GamePlayer = {
  playerId: number;
  /** "Title Name (Faction)". */
  rulerLabel: string;
  rulerTitle: string;
  rulerName: string;
  /** Null while the player has not defined themselves. */
  rulerGender: "Male" | "Female" | null;
  factionName: string;
  /** The faction's colour, or null while the player has not picked one. */
  factionColour: string | null;
  /** What the faction's people are called as a group. */
  peopleName: string;
  /** What one of them is called. */
  demonym: string;
  language: string;
  /** Root-relative path to the ruler's portrait. Empty on a slot predating the column. */
  rulerPortraitPath: string;
  status: GamePlayerStatus;
};

type GamePlayersWireDto = Partial<{ players: Partial<GamePlayer>[] }>;

/** The player and everybody they have met, whatever their status. Anybody else is left out. The API reads the game and player from the game token. */
export async function getGamePlayers(): Promise<GamePlayer[]> {
  const { data } = await http.get<GamePlayersWireDto>("/player/game-players");

  return (data.players ?? [])
    .filter((player) => player.playerId != null)
    .map((player) => ({
      playerId: player.playerId!,
      rulerLabel: player.rulerLabel ?? "",
      rulerTitle: player.rulerTitle ?? "",
      rulerName: player.rulerName ?? "",
      rulerGender: player.rulerGender ?? null,
      factionName: player.factionName ?? "",
      factionColour: player.factionColour ?? null,
      peopleName: player.peopleName ?? "",
      demonym: player.demonym ?? "",
      language: player.language ?? "",
      rulerPortraitPath: player.rulerPortraitPath ?? "",
      status: player.status ?? "Active",
    }));
}
