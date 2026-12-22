import { useMemo } from "react";

import { Button, PagedDialog } from "@/components/ui";
import type { GamePlayer } from "@/features/game/api/gamePlayersApi";
import KnownPeoplesTable from "./KnownPeoplesTable";

interface ForeignAdvisorDialogProps {
  show: boolean;
  onClose: () => void;
  /** The player and everybody they have met, as the game-players query returns them. */
  players: readonly GamePlayer[];
  /** The player viewing, left out of the list. */
  playerId: number | undefined;
}

/**
 * Foreign Advisor dialog.
 *
 * <remarks>
 * <para>
 * Opened from the Advisors group of the game toolbar. Its first page lists the other peoples the player has met; anybody not yet met is never sent to the
 * client, so the list cannot hint at how many there are. The section carries no icon, so its label shows on the tab, which is why the nav column is sized
 * to its content.
 * </para>
 * </remarks>
 */
export default function ForeignAdvisorDialog({ show, onClose, players, playerId }: ForeignAdvisorDialogProps) {
  const knownPeoples = useMemo(() => players.filter((player) => player.playerId !== playerId), [players, playerId]);

  return (
    <PagedDialog
      open={show}
      title="Foreign Advisor"
      size="lg"
      height={340}
      sidebarWidth="content"
      panelClassName="thick-border-modal"
      onCancel={onClose}
      footer={
        <Button variant="secondary" onClick={onClose}>
          Close
        </Button>
      }
      sections={[
        {
          key: "known-peoples",
          label: "Known Peoples",
          count: knownPeoples.length,
          content: <KnownPeoplesTable players={knownPeoples} />,
        },
      ]}
    />
  );
}
