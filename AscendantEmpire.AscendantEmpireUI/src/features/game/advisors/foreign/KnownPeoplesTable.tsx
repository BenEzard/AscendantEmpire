import type { GamePlayer } from "@/features/game/api/gamePlayersApi";

export interface KnownPeoplesTableProps {
  /** The peoples the player has met, never the player themselves. */
  players: readonly GamePlayer[];
}

const HEADER_CELL = "border-b border-slate-200 px-3 py-1.5 font-medium";
const BODY_CELL = "border-b border-slate-100 px-3 py-1.5";

/** Every other people the player has met: their ruler, faction, people and standing in the game. */
export default function KnownPeoplesTable({ players }: KnownPeoplesTableProps) {
  if (players.length === 0) {
    return (
      <p className="p-4 text-sm text-slate-500" data-testid="known-peoples-empty">
        You have not met any other peoples yet.
      </p>
    );
  }

  return (
    // Separate borders, because a collapsed header border scrolls away from a sticky header.
    <table className="w-full border-separate border-spacing-0 text-sm" data-testid="known-peoples-table">
      <thead className="sticky top-0 bg-slate-50 text-left text-xs text-slate-600">
        <tr>
          <th className={HEADER_CELL}>
            <span className="sr-only">Portrait</span>
          </th>
          <th className={HEADER_CELL}>Ruler</th>
          <th className={HEADER_CELL}>Faction</th>
          <th className={HEADER_CELL}>People</th>
          <th className={HEADER_CELL}>Language</th>
        </tr>
      </thead>
      <tbody>
        {players.map((player) => {
          const ruler = `${player.rulerTitle} ${player.rulerName}`;

          return (
            <tr key={player.playerId} data-testid={`known-people-${player.playerId}`}>
              <td className={`${BODY_CELL} w-12`}>
                {player.rulerPortraitPath !== "" && (
                  <img src={player.rulerPortraitPath} alt={`Portrait of ${ruler}`} className="h-10 w-auto rounded border border-slate-300" />
                )}
              </td>
              <td className={BODY_CELL}>{ruler}</td>
              <td className={BODY_CELL}>
                <span className="inline-flex items-center gap-2">
                  {player.factionColour != null && (
                    <span aria-hidden="true" className="h-3 w-3 rounded border border-slate-500" style={{ backgroundColor: player.factionColour }} />
                  )}
                  {player.factionName}
                </span>
              </td>
              <td className={BODY_CELL}>{player.peopleName}</td>
              <td className={BODY_CELL}>{player.language}</td>
            </tr>
          );
        })}
      </tbody>
    </table>
  );
}
