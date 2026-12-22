import { render, screen } from "@testing-library/react";

import type { GamePlayer } from "@/features/game/api/gamePlayersApi";
import ForeignAdvisorDialog from "../ForeignAdvisorDialog";

function player(playerId: number, overrides: Partial<GamePlayer> = {}): GamePlayer {
  return {
    playerId,
    rulerLabel: "",
    rulerTitle: "King",
    rulerName: `Ruler ${playerId}`,
    rulerGender: "Male",
    factionName: `Faction ${playerId}`,
    factionColour: "#336699",
    peopleName: `People ${playerId}`,
    demonym: `Person ${playerId}`,
    language: `Tongue ${playerId}`,
    rulerPortraitPath: "",
    status: "Active",
    ...overrides,
  };
}

const knownPeopleRows = () => screen.queryAllByTestId(/^known-people-\d+$/);

/** The players list holds the viewer too, but the Foreign Advisor is about everybody else. */
it("lists the peoples the player has met, leaving the player themselves out", () => {
  render(<ForeignAdvisorDialog show onClose={() => {}} players={[player(1), player(2), player(3)]} playerId={1} />);

  expect(knownPeopleRows().map((row) => row.dataset.testid)).toEqual(["known-people-2", "known-people-3"]);
  expect(screen.getByTestId("known-people-2")).toHaveTextContent("King Ruler 2");
  expect(screen.getByTestId("known-people-2")).toHaveTextContent("Faction 2");
});

/** A player who has met nobody is told so, rather than shown an empty table. */
it("says so when the player has met nobody yet", () => {
  render(<ForeignAdvisorDialog show onClose={() => {}} players={[player(1)]} playerId={1} />);

  expect(knownPeopleRows()).toHaveLength(0);
  expect(screen.getByTestId("known-peoples-empty")).toHaveTextContent("You have not met any other peoples yet.");
});
