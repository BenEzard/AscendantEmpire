import type { MatchMakingSlot } from "./MatchMakingSlot";

// Mirrors the API's IMatchMakingGame (camelCased by ASP.NET's JSON serializer).
export type MatchMakingGame = {
  gameId: number;
  gameName: string;
  numberOfPlayers: number;
  mapWidth: number;
  mapHeight: number;
  // False while the lobby is still filling, which takes two steps: every seat claimed, then every player defined. A game
  // can therefore be full and still not started — the slots' `isDefined` is what tells those two waits apart.
  hasStarted: boolean;
  // True only when the game is under way and its campaign turn is this logged-in user's; what the Play button shows on.
  isYourTurn: boolean;
  slots: MatchMakingSlot[];
};
