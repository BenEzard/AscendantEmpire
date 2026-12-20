import type { ReactNode } from "react";
import { Button, Modal } from "@/components/ui";
import type { GamePlayer } from "@/features/game/api/gamePlayersApi";

export interface IntroductionCardProps {
  /** The peoples being introduced. Empty closes the card. */
  players: readonly GamePlayer[];
  onClose: () => void;
}

function Detail({ term, children }: { term: string; children: ReactNode }) {
  return (
    <>
      <dt className="font-semibold text-slate-600">{term}</dt>
      <dd>{children}</dd>
    </>
  );
}

function Introduction({ player }: { player: GamePlayer }) {
  const ruler = `${player.rulerTitle} ${player.rulerName}`;

  return (
    <section aria-label={ruler} className="flex flex-wrap items-start gap-4 py-3">
      {player.rulerPortraitPath !== "" && <img src={player.rulerPortraitPath} alt={`Portrait of ${ruler}`} className="h-32 w-auto rounded border border-slate-300" />}

      <div className="min-w-0 flex-1">
        <h3 className="mb-2 text-base font-semibold">{ruler}</h3>

        <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-1 text-sm">
          <Detail term="Gender">{player.rulerGender ?? "Not known"}</Detail>
          <Detail term="Faction">{player.factionName}</Detail>
          <Detail term="Colour">
            {player.factionColour == null ? (
              "None chosen"
            ) : (
              <span className="inline-flex items-center gap-2">
                <span aria-hidden="true" className="h-4 w-4 rounded border border-slate-500" style={{ backgroundColor: player.factionColour }} />
                {player.factionColour}
              </span>
            )}
          </Detail>
          <Detail term="People">{player.peopleName}</Detail>
          <Detail term="Demonym">{player.demonym}</Detail>
          <Detail term="Language">{player.language}</Detail>
        </dl>
      </div>
    </section>
  );
}

/** Everything learned about the peoples just met, several to one card. */
export default function IntroductionCard({ players, onClose }: IntroductionCardProps) {
  return (
    <Modal
      open={players.length > 0}
      title="First contact"
      onClose={onClose}
      scrollBody
      footer={
        <Button variant="primary" onClick={onClose}>
          Continue
        </Button>
      }>
      <div className="divide-y divide-slate-200">
        {players.map((player) => (
          <Introduction key={player.playerId} player={player} />
        ))}
      </div>
    </Modal>
  );
}
