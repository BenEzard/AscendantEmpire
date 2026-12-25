import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import { getOrganisationTags } from "@/features/game/advisors/military/militaryApi";

import CreateForcesDialog, { type CreateForcesMode } from "../CreateForcesDialog";

vi.mock("@/features/game/advisors/military/militaryApi", () => ({
  getOrganisationTags: vi.fn(async () => [
    { id: 1, code: "infantry", leadershipModel: "Commissioned" },
    { id: 2, code: "ranged", leadershipModel: "Commissioned" },
    { id: 3, code: "settler", leadershipModel: "Unled", unledBaseSize: 25, unledDefaultSize: 200, unledMaxSize: 200 },
  ]),
  getOrganisationStructure: async (tagId: number) => ({
    movementDomain: "Land",
    maxTiers: 2,
    rankTitles: ["Lieutenant", "Captain", "Major"],
    tiers: [
      { tierIndex: 1, name: "Company", multiplier: tagId === 1 ? 10 : 5 },
      { tierIndex: 2, name: "Platoon", multiplier: 5 },
      { tierIndex: 3, name: "Battalion", multiplier: 2 },
    ],
  }),
}));

function renderDialog(mode: CreateForcesMode) {
  const onClose = vi.fn();
  const onRecruitForce = vi.fn();

  render(
    <QueryClientProvider client={new QueryClient()}>
      <CreateForcesDialog mode={mode} gameId={1} playerId={2} onClose={onClose} onRecruitForce={onRecruitForce} />
    </QueryClientProvider>,
  );

  return { onClose, onRecruitForce };
}

/** Picks a unit and waits for its organisation, without which it cannot be recruited. */
async function selectUnit(name: string) {
  await userEvent.click(screen.getByRole("button", { name }));
  await waitFor(() => expect(screen.getByRole("button", { name: "Select" })).toBeEnabled());
}

/** Moves the slider to the unit's nth size, counted from 0. */
function chooseSize(index: number) {
  fireEvent.change(screen.getByRole("slider", { name: "Troops" }), { target: { value: String(index) } });
}

describe("CreateForcesDialog", () => {
  it("narrows the grid to the chosen service", async () => {
    renderDialog("force");

    await userEvent.click(screen.getByRole("radio", { name: "Navy" }));

    expect(screen.getByRole("button", { name: "Submarine" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Spearman" })).not.toBeInTheDocument();
  });

  /** The dialog stops key presses at its own edge, which must not cost the search field its typing. */
  it("narrows the grid to names containing the search text, whatever its case", async () => {
    renderDialog("force");

    await userEvent.type(screen.getByRole("searchbox", { name: "Search units" }), "SPEAR");

    expect(screen.getByRole("button", { name: "Spearman" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Scout" })).not.toBeInTheDocument();
  });

  it("applies the service and the search together", async () => {
    renderDialog("force");

    await userEvent.click(screen.getByRole("radio", { name: "Navy" }));
    await userEvent.type(screen.getByRole("searchbox", { name: "Search units" }), "spear");

    expect(screen.getByText("No units match these filters.")).toBeInTheDocument();
  });

  /** A commissioned unit may only be as big as one of its tiers. While the data is mocked, tiers past the player's own are filled in with the defaults. */
  it("offers the tier sizes of the unit's organisation, starting again for each unit", async () => {
    renderDialog("force");

    expect(screen.getByRole("button", { name: "Select" })).toBeDisabled();
    expect(screen.getByRole("slider", { name: "Troops" })).toBeDisabled();

    await selectUnit("Spearman");
    expect(screen.getByRole("slider", { name: "Troops" })).toHaveAttribute("max", "4");
    chooseSize(1);
    expect(screen.getByText("50 troops")).toBeInTheDocument();

    await selectUnit("Bowman");
    expect(screen.getByText("5 troops")).toBeInTheDocument();
  });

  it("says so when the unit has no organisation to size it by", async () => {
    renderDialog("force");

    await userEvent.click(screen.getByRole("button", { name: "Scout" }));

    expect(await screen.findByText("This unit has no military organisation.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Select" })).toBeDisabled();
  });

  it("hands back the selected Force and closes", async () => {
    const { onClose, onRecruitForce } = renderDialog("force");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(screen.getByRole("button", { name: "Select" }));

    expect(onRecruitForce).toHaveBeenCalledExactlyOnceWith({ unitTemplateId: 4, troops: 50 });
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  /** A Command still has its hierarchy to settle, so nothing is handed back yet. */
  it("draws the Force in Hierarchy under its officers, staying open, when recruiting a Command", async () => {
    const { onClose, onRecruitForce } = renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(screen.getByRole("button", { name: "Select" }));

    const tree = within(screen.getByRole("list", { name: "Command hierarchy" }));
    expect(tree.getByText("Spearman Platoon")).toBeInTheDocument();
    expect(tree.getAllByRole("img", { name: "Lieutenant" })).toHaveLength(5);
    expect(tree.getAllByRole("img", { name: "Captain" })).toHaveLength(1);
    expect(tree.getAllByRole("img", { name: "Major" })).toHaveLength(1);
    expect(screen.getByRole("button", { name: "Recruitment Options" })).toHaveAttribute("aria-expanded", "false");
    expect(onRecruitForce).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
  });

  /** Folding Hierarchy away unmounts the tree, which must not reopen what the player closed. */
  it("collapses a branch into one placeholder, which outlasts a visit to Recruitment Options, and expands it again", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    expect(screen.getAllByText("Company")).toHaveLength(5);

    await userEvent.click(screen.getByRole("button", { name: "Spearman Platoon branch" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));

    expect(screen.getByText("5 Companies")).toBeInTheDocument();
    expect(screen.queryByText("Company")).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Spearman Platoon branch" }));

    expect(screen.getAllByText("Company")).toHaveLength(5);
  });

  it("collapses and expands a whole level at once", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(2);
    await userEvent.click(screen.getByRole("button", { name: "Select" }));

    // Level 3 starts collapsed.
    expect(screen.getAllByText("5 Companies")).toHaveLength(2);

    await userEvent.click(screen.getByRole("button", { name: "Collapse Level 2" }));

    expect(screen.getByText("2 Platoons")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Expand Level 3" })).toBeDisabled();

    await userEvent.click(screen.getByRole("button", { name: "Expand Level 2" }));
    await userEvent.click(screen.getByRole("button", { name: "Expand Level 3" }));

    expect(screen.getAllByText("Company")).toHaveLength(10);
  });

  it("keeps a level collapsed for a Force added later", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.click(screen.getByRole("button", { name: "Collapse Level 2" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(screen.getByRole("button", { name: "Select" }));

    expect(screen.getAllByText("5 Companies")).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Expand Level 2" })).toBeEnabled();
  });

  /** A Command is built from several units, so filtering afresh for each would be tedious. */
  it("keeps the filters after a Select", async () => {
    renderDialog("command");

    await userEvent.click(screen.getByRole("radio", { name: "Army" }));
    await userEvent.type(screen.getByRole("searchbox", { name: "Search units" }), "spear");
    await selectUnit("Spearman");
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));

    expect(screen.getByRole("searchbox", { name: "Search units" })).toHaveValue("spear");
    expect(screen.getByRole("radio", { name: "Army" })).toBeChecked();
  });

  /** Escape in the question answers the question; it must not also close the dialog behind it. */
  it("asks before discarding a Command with Forces in it", async () => {
    const { onClose } = renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.keyboard("{Escape}");
    expect(screen.getByText("Discard Command")).toBeInTheDocument();

    await userEvent.keyboard("{Escape}");
    expect(screen.queryByText("Discard Command")).not.toBeInTheDocument();
    expect(onClose).not.toHaveBeenCalled();

    await userEvent.click(screen.getByRole("button", { name: "Cancel" }));
    await userEvent.click(screen.getByRole("button", { name: "Discard" }));
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it("says the organisation is loading while a selected unit waits on it", async () => {
    vi.mocked(getOrganisationTags).mockReturnValueOnce(new Promise(() => {}));
    renderDialog("force");

    await userEvent.click(screen.getByRole("button", { name: "Spearman" }));

    expect(screen.getByText("Loading your military organisation…")).toBeInTheDocument();
  });

  /** Selecting the same unit twice means two Forces, not one replaced or topped up. */
  it("adds another Force to Hierarchy with each Select", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await selectUnit("Bowman");
    await userEvent.click(screen.getByRole("button", { name: "Select" }));

    const tree = within(screen.getByRole("list", { name: "Command hierarchy" }));
    expect(tree.getAllByText("Spearman Company")).toHaveLength(2);
    expect(tree.getAllByText("Bowman Company")).toHaveLength(1);
  });

  it("lists the Forces above the tree in the order they were added", async () => {
    renderDialog("command");

    for (const name of ["Spearman", "Bowman", "Warrior"]) {
      await selectUnit(name);
      await userEvent.click(screen.getByRole("button", { name: "Select" }));
      await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    }

    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));

    const cards = within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem");
    expect(cards.map((card) => card.textContent)).toEqual(["Spearman Company10", "Bowman Company5", "Warrior Company10"]);
  });

  /** The two are alike but for their branches, so a mix-up over which went would show as the wrong one being collapsed. */
  it("removes only the Force whose card was used, leaving the others' branches as they were", async () => {
    renderDialog("command");

    await selectUnit("Spearman");
    chooseSize(1);
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.click(screen.getAllByRole("button", { name: "Spearman Platoon branch" })[1]);

    await userEvent.click(screen.getAllByRole("button", { name: "Remove Spearman Platoon" })[0]);

    expect(within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem")).toHaveLength(1);
    expect(screen.getByText("5 Companies")).toBeInTheDocument();
    expect(screen.queryByText("Company")).not.toBeInTheDocument();
  });

  /** The button goes with its card; were focus lost with it, Escape would close the Settlement Manager beneath as well. */
  it("still answers Escape itself after the last Force is removed", async () => {
    const { onClose } = renderDialog("command");
    const onWindowKeyDown = vi.fn();

    await selectUnit("Spearman");
    await userEvent.click(screen.getByRole("button", { name: "Select" }));
    await userEvent.click(screen.getByRole("button", { name: "Remove Spearman Company" }));
    window.addEventListener("keydown", onWindowKeyDown);
    await userEvent.keyboard("{Escape}");
    window.removeEventListener("keydown", onWindowKeyDown);

    expect(screen.getByText(/^Select a unit in Recruitment Options/)).toBeInTheDocument();
    expect(onClose).toHaveBeenCalledTimes(1);
    expect(onWindowKeyDown).not.toHaveBeenCalled();
  });

  /** Folding Recruitment Options unmounts it, so a selection held inside it would be lost on a visit to Hierarchy. */
  it("describes the selected unit, and still does after a visit to Hierarchy", async () => {
    renderDialog("command");

    await userEvent.click(screen.getByRole("button", { name: "Spearman" }));
    expect(within(screen.getByRole("complementary", { name: "Unit information" })).getByRole("heading", { name: "Spearman" })).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));

    expect(within(screen.getByRole("complementary", { name: "Unit information" })).getByRole("heading", { name: "Spearman" })).toBeInTheDocument();
  });
});
