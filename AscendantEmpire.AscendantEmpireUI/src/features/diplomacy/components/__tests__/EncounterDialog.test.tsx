import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { Encounter } from "../../api/encountersApi";
import EncounterDialog, { type EncounterDialogProps } from "../EncounterDialog";

function encounter(overrides: Partial<Encounter> = {}): Encounter {
  return {
    campaignMapTileId: 112,
    xCoord: 4,
    yCoord: 1,
    ownUnitInstanceIds: [7, 8],
    attackingUnitInstanceIds: [7],
    enemyPlayerIds: [2],
    isSpottedByEnemy: false,
    options: ["MakeContact", "Attack", "RemainHidden"],
    ...overrides,
  };
}

function renderDialog(props: Partial<EncounterDialogProps> = {}) {
  const onChoose = vi.fn();
  const onDismiss = vi.fn();

  render(
    <EncounterDialog encounter={encounter()} factionNameByPlayerId={new Map([[3, "Rome"]])} onChoose={onChoose} onDismiss={onDismiss} isPending={false} error={null} {...props} />,
  );

  return { onChoose, onDismiss };
}

/** The choices alone, without the dialog's own close button. */
function choiceLabels(): (string | null)[] {
  return screen
    .getAllByRole("button")
    .filter((button) => button.getAttribute("aria-label") !== "Close")
    .map((button) => button.textContent);
}

describe("EncounterDialog", () => {
  it.each([
    [["MakeContact", "Attack", "RemainHidden"], ["Make Contact", "Attack", "Remain Hidden"]],
    [["MakeContact", "Attack"], ["Make Contact", "Attack"]],
    [["Attack", "RemainHidden"], ["Attack", "Remain Hidden"]],
    [["Attack", "LeaveBe"], ["Attack", "Leave Be"]],
  ] as const)("offers exactly what the encounter allows, in order: %s", (options, labels) => {
    renderDialog({ encounter: encounter({ options: [...options] }) });

    expect(choiceLabels()).toEqual(labels);
  });

  it("reports the option chosen", async () => {
    const { onChoose } = renderDialog();

    await userEvent.click(screen.getByRole("button", { name: "Remain Hidden" }));

    expect(onChoose).toHaveBeenCalledExactlyOnceWith("RemainHidden");
  });

  it.each([
    ["a people not met", [2], "You have discovered An Unknown People"],
    ["a people already met", [3], "You have discovered Rome"],
    ["several strangers, without counting them", [2, 5], "You have discovered An Unknown People"],
    ["a stranger beside somebody met", [2, 3], "You have discovered An Unknown People and Rome"],
  ])("is headed for %s", (_, enemyPlayerIds, heading) => {
    renderDialog({ encounter: encounter({ enemyPlayerIds }) });

    expect(screen.getByText(heading)).toBeInTheDocument();
  });

  it.each([
    [false, "They have not seen you."],
    [true, "They have seen you."],
  ])("says whether the player has been seen: %s", (isSpottedByEnemy, text) => {
    renderDialog({ encounter: encounter({ isSpottedByEnemy }) });

    expect(screen.getByText(text)).toBeInTheDocument();
  });

  it("disables Attack and says why when every force there is building", () => {
    renderDialog({ encounter: encounter({ attackingUnitInstanceIds: [] }) });

    const attack = screen.getByRole("button", { name: "Attack" });

    expect(attack).toBeDisabled();
    expect(attack).toHaveAccessibleDescription("Your forces here are building, so they cannot attack.");
    expect(screen.getByRole("button", { name: "Make Contact" })).toBeEnabled();
  });

  /** Escape happens by accident, so it must not answer for the player. */
  it("dismisses on Escape without choosing anything", async () => {
    const { onChoose, onDismiss } = renderDialog();

    await userEvent.keyboard("{Escape}");

    expect(onDismiss).toHaveBeenCalledOnce();
    expect(onChoose).not.toHaveBeenCalled();
  });

  it("shows why the last choice was refused", () => {
    renderDialog({ error: "There is nobody here to meet." });

    expect(screen.getByRole("alert")).toHaveTextContent("There is nobody here to meet.");
  });

  it("takes no second choice while one is in flight", () => {
    renderDialog({ isPending: true });

    expect(screen.getByRole("button", { name: "Make Contact" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Remain Hidden" })).toBeDisabled();
  });

  it("stays closed while there is no encounter", () => {
    renderDialog({ encounter: null });

    expect(screen.queryByRole("button")).not.toBeInTheDocument();
  });
});
