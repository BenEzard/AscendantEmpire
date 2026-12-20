import { render, screen, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { GamePlayer } from "@/features/game/api/gamePlayersApi";
import IntroductionCard from "../IntroductionCard";

function player(overrides: Partial<GamePlayer> = {}): GamePlayer {
  return {
    playerId: 2,
    rulerLabel: "Queen Boudica (Iceni Realm)",
    rulerTitle: "Queen",
    rulerName: "Boudica",
    rulerGender: "Female",
    factionName: "Iceni Realm",
    factionColour: "#aa3300",
    peopleName: "Iceni",
    demonym: "Icenian",
    language: "Brittonic",
    rulerPortraitPath: "/portraits/07_northern_queen.png",
    status: "Active",
    ...overrides,
  };
}

describe("IntroductionCard", () => {
  it("shows everything learned at first contact", () => {
    render(<IntroductionCard players={[player()]} onClose={vi.fn()} />);

    const card = within(screen.getByRole("region", { name: "Queen Boudica" }));

    expect(card.getByRole("img", { name: "Portrait of Queen Boudica" })).toHaveAttribute("src", "/portraits/07_northern_queen.png");

    const terms = card.getAllByRole("term").map((term) => term.textContent);
    const details = card.getAllByRole("definition").map((definition) => definition.textContent);

    expect(terms.map((term, index) => [term, details[index]])).toEqual([
      ["Gender", "Female"],
      ["Faction", "Iceni Realm"],
      ["Colour", "#aa3300"],
      ["People", "Iceni"],
      ["Demonym", "Icenian"],
      ["Language", "Brittonic"],
    ]);
  });

  it("puts several introductions on one card", () => {
    render(<IntroductionCard players={[player(), player({ playerId: 3, rulerTitle: "King", rulerName: "Cunobelin" })]} onClose={vi.fn()} />);

    expect(screen.getAllByRole("region").map((region) => region.getAttribute("aria-label"))).toEqual(["Queen Boudica", "King Cunobelin"]);
  });

  it("closes from its own button", async () => {
    const onClose = vi.fn();

    render(<IntroductionCard players={[player()]} onClose={onClose} />);

    await userEvent.click(screen.getByRole("button", { name: "Continue" }));

    expect(onClose).toHaveBeenCalledOnce();
  });

  it("stays closed with nobody to introduce", () => {
    render(<IntroductionCard players={[]} onClose={vi.fn()} />);

    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });
});
