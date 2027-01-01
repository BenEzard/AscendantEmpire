import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { fireEvent, render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import { getOfficerRanks, getOrganisationTags } from "@/features/game/advisors/military/militaryApi";
import { recruitCommand } from "@/features/settlements/api/settlementCommandsApi";
import { getPlayerTemplates } from "@/features/unitdesign/api/templatesApi";

import CreateForcesDialog from "../CreateForcesDialog";
import { officerRanks } from "./officerRankFixtures";
import { templateSummary } from "./unitTemplateFixtures";

vi.mock("@/features/settlements/api/settlementCommandsApi", () => ({ recruitCommand: vi.fn() }));
vi.mock("@/features/unitdesign/api/templatesApi", () => ({ getPlayerTemplates: vi.fn() }));

vi.mock("@/features/game/advisors/military/militaryApi", () => ({
  getOfficerRanks: vi.fn(),
  getOrganisationTags: vi.fn(async () => [
    { id: 1, code: "infantry", leadershipModel: "Commissioned" },
    { id: 2, code: "ranged", leadershipModel: "Commissioned" },
    { id: 3, code: "settler", leadershipModel: "Unled", unledBaseSize: 25, unledDefaultSize: 200, unledMaxSize: 200, countsTowardsCommandLimit: false },
    { id: 4, code: "militia", leadershipModel: "Commissioned" },
  ]),
  getOrganisationStructure: async (tagId: number) => ({
    movementDomain: "Land",
    maxTiers: tagId === 4 ? 1 : 3,
    rankTitles: ["Lieutenant", "Captain", "Major"],
    rankMaxSoldiers: [44, 220, 1000],
    tiers: [
      { tierIndex: 1, name: "Company", multiplier: FORMATION_SIZES[tagId] },
      { tierIndex: 2, name: "Platoon", multiplier: 5 },
      { tierIndex: 3, name: "Battalion", multiplier: 2 },
    ],
  }),
}));

/** The smallest formation of each commissioned organisation, by tag id. */
const FORMATION_SIZES: Record<number, number> = { 1: 10, 2: 5, 4: 30 };

function renderDialog() {
  const onClose = vi.fn();
  const onUnitRecruited = vi.fn();

  render(
    <QueryClientProvider client={new QueryClient({ defaultOptions: { queries: { retry: false } } })}>
      <CreateForcesDialog open gameId={1} playerId={2} settlementId={7} onClose={onClose} onUnitRecruited={onUnitRecruited} />
    </QueryClientProvider>,
  );

  return { onClose, onUnitRecruited };
}

function addButton() {
  return screen.getByRole("button", { name: "Add to Command" });
}

function recruitButton() {
  return screen.getByRole("button", { name: "Recruit" });
}

/** Picks a unit and waits for its organisation, without which it cannot be recruited. */
async function selectUnit(name: string) {
  await userEvent.click(await screen.findByRole("button", { name }));
  await waitFor(() => expect(addButton()).toBeEnabled());
}

/** Moves the slider to this many of the unit's smallest formations. */
function chooseFormations(count: number) {
  fireEvent.change(screen.getByRole("slider", { name: "Troops" }), { target: { value: String(count - 1) } });
}

/** Keeps the server from answering a recruit until the function returned is called. */
function holdRecruiting() {
  let finishRecruiting = () => {};
  vi.mocked(recruitCommand).mockReturnValue(new Promise((resolve) => (finishRecruiting = () => resolve({ forceName: "Spearman Command" }))));

  return () => finishRecruiting();
}

describe("CreateForcesDialog", () => {
  beforeEach(() => {
    vi.mocked(recruitCommand).mockReset().mockResolvedValue({ forceName: "Spearman Command" });
    vi.mocked(getOfficerRanks).mockResolvedValue(officerRanks("Land", [44, 220, 1000]));
    vi.mocked(getPlayerTemplates).mockResolvedValue([
      templateSummary(2, "Scout", { organisationTagCode: "scout" }),
      templateSummary(3, "Warrior"),
      templateSummary(4, "Spearman"),
      templateSummary(5, "Settler", { organisationTagCode: "settler" }),
      templateSummary(7, "Bowman", { organisationTagCode: "ranged" }),
      templateSummary(9, "Submarine", { movementDomain: "BelowWater" }),
      templateSummary(10, "Nomad", { organisationTagCode: null }),
      templateSummary(11, "Militiaman", { organisationTagCode: "militia" }),
    ]);
  });

  /** The usual case early in a game, when a slider that will not move needs explaining. */
  it("explains why a unit can only be recruited at one size, and only then", async () => {
    vi.mocked(getOfficerRanks).mockResolvedValue(officerRanks("Land", [44]));
    renderDialog();

    await selectUnit("Militiaman");
    expect(screen.getByRole("slider", { name: "Troops" })).toBeDisabled();
    expect(screen.getByRole("img", { name: /^No other size fits/ })).toBeInTheDocument();

    await selectUnit("Spearman");
    expect(screen.queryByRole("img", { name: /^No other size fits/ })).not.toBeInTheDocument();
  });

  it("says the units are loading until they arrive", async () => {
    vi.mocked(getPlayerTemplates).mockReturnValue(new Promise(() => {}));
    renderDialog();

    expect(screen.getByText("Loading your units…")).toBeInTheDocument();
  });

  it("says so when the player has no units to recruit, rather than blaming the filters", async () => {
    vi.mocked(getPlayerTemplates).mockResolvedValue([]);
    renderDialog();

    expect(await screen.findByText("You have no units to recruit yet.")).toBeInTheDocument();
  });

  it("says so when the units could not be loaded", async () => {
    vi.mocked(getPlayerTemplates).mockRejectedValue(new Error("Offline"));
    renderDialog();

    expect(await screen.findByText("Your units could not be loaded.")).toBeInTheDocument();
  });

  it("narrows the grid to the chosen domain", async () => {
    renderDialog();

    await userEvent.click(screen.getByRole("radio", { name: "Below Water" }));

    expect(await screen.findByRole("button", { name: "Submarine" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Spearman" })).not.toBeInTheDocument();
  });

  /** The dialog stops key presses at its own edge, which must not cost the search field its typing. */
  it("narrows the grid to names containing the search text, whatever its case", async () => {
    renderDialog();

    await userEvent.type(screen.getByRole("searchbox", { name: "Search units" }), "SPEAR");

    expect(await screen.findByRole("button", { name: "Spearman" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Scout" })).not.toBeInTheDocument();
  });

  /** A size chosen for one unit may not be legal for the next. */
  it("starts the size again when another unit is picked", async () => {
    renderDialog();

    await selectUnit("Spearman");
    chooseFormations(2);
    expect(screen.getByRole("slider", { name: "Troops" })).toHaveValue("1");

    await selectUnit("Bowman");
    expect(screen.getByRole("slider", { name: "Troops" })).toHaveValue("0");
  });

  it.each([
    { unit: "Scout", why: "its organisation is not one the server knows" },
    { unit: "Nomad", why: "it carries no organisation" },
  ])("says so when the unit cannot be sized because $why", async ({ unit }) => {
    renderDialog();

    await userEvent.click(await screen.findByRole("button", { name: unit }));

    expect(await screen.findByText("This unit has no military organisation.")).toBeInTheDocument();
    expect(addButton()).toBeDisabled();
    expect(recruitButton()).toBeDisabled();
  });

  /** One kind of unit needs no step but choosing it. The name is the server's, which is what the map will show. */
  it("recruits the selected unit as a Command by itself, says so and closes", async () => {
    const { onClose, onUnitRecruited } = renderDialog();
    expect(recruitButton()).toBeDisabled();

    await selectUnit("Spearman");
    chooseFormations(3);
    await userEvent.click(recruitButton());

    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
    expect(recruitCommand).toHaveBeenCalledExactlyOnceWith(7, [{ unitTemplateId: 4, troops: 30 }]);
    expect(onUnitRecruited).toHaveBeenCalledExactlyOnceWith("Spearman Command recruited with 30 troops.");
  });

  /** The player keeps their choices, so they can fix what was refused and try again. */
  it("stays open and gives the server's reason when the selected unit is refused, until another is picked", async () => {
    vi.mocked(recruitCommand).mockRejectedValue(new Error("It is not your turn."));
    const { onClose, onUnitRecruited } = renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(recruitButton());

    expect(await screen.findByText("It is not your turn.")).toBeInTheDocument();
    expect(recruitButton()).toBeEnabled();
    expect(onUnitRecruited).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();

    await selectUnit("Bowman");
    await waitFor(() => expect(screen.queryByText("It is not your turn.")).not.toBeInTheDocument());
  });

  /** Otherwise a second click would recruit a second Command. */
  it("cannot recruit again while the first is being sent, even once another unit is picked", async () => {
    const finishRecruiting = holdRecruiting();
    const { onClose } = renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(recruitButton());
    await userEvent.click(screen.getByRole("button", { name: "Bowman" }));
    expect(recruitButton()).toBeDisabled();
    expect(addButton()).toBeDisabled();

    finishRecruiting();
    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
  });

  /** The total is what the player goes by, so it must match what is sent. */
  it("recruits every Force added to the Command together, leaving out a unit only selected, as its total does", async () => {
    vi.mocked(recruitCommand).mockResolvedValue({ forceName: "Command" });
    const { onClose, onUnitRecruited } = renderDialog();

    await selectUnit("Spearman");
    chooseFormations(5);
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await selectUnit("Bowman");
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await selectUnit("Warrior");
    expect(screen.getByText("55 / 1,000 troops")).toBeInTheDocument();
    await userEvent.click(recruitButton());

    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
    expect(recruitCommand).toHaveBeenCalledExactlyOnceWith(7, [
      { unitTemplateId: 4, troops: 50 },
      { unitTemplateId: 7, troops: 5 },
    ]);
    expect(onUnitRecruited).toHaveBeenCalledExactlyOnceWith("Command recruited with 55 troops.");
  });

  it("fills the Command up to its limit, and then takes only settlers until a Unit is removed", async () => {
    vi.mocked(getOfficerRanks).mockResolvedValue(officerRanks("Land", [44]));
    renderDialog();

    await selectUnit("Spearman");
    chooseFormations(3);
    expect(screen.getByText("30 / 44 troops")).toBeInTheDocument();
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    expect(screen.getByRole("slider", { name: "Troops" })).toHaveAttribute("aria-valuetext", "10 troops");

    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    expect(addButton()).toBeDisabled();
    expect(screen.getByText("This Command has room for 4 more troops, and this unit needs at least 10.")).toBeInTheDocument();

    await selectUnit("Settler");
    await userEvent.click(addButton());
    expect(screen.getByText("40 / 44 troops (200 don't count)")).toBeInTheDocument();

    await userEvent.click(screen.getAllByRole("button", { name: /^Remove Spearman/ })[1]);
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await selectUnit("Spearman");
  });

  it.each([
    { limits: [44], isAllowed: false },
    { limits: [44, 220], isAllowed: true },
  ])("adds a second type of unit that needs officers under limits of $limits: $isAllowed", async ({ limits, isAllowed }) => {
    vi.mocked(getOfficerRanks).mockResolvedValue(officerRanks("Land", limits));
    renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(screen.getByRole("button", { name: "Warrior" }));

    expect(addButton().hasAttribute("disabled")).toBe(!isAllowed);
    expect(screen.queryAllByText(/^Your officers can each lead only one type of unit/)).toHaveLength(isAllowed ? 0 : 1);
    expect(recruitButton()).toBeEnabled();
  });

  it("says so when the officer ranks cannot be read, as there is then no limit to go by", async () => {
    vi.mocked(getOfficerRanks).mockRejectedValue(new Error("Offline"));
    renderDialog();

    await userEvent.click(await screen.findByRole("button", { name: "Spearman" }));

    expect(await screen.findByText("Your military organisation could not be loaded.")).toBeInTheDocument();
    expect(recruitButton()).toBeDisabled();
  });

  /** The player may have spent a while building it, so a refusal must not cost them the Command. */
  it("keeps the Command and gives the server's reason when it is refused", async () => {
    vi.mocked(recruitCommand).mockRejectedValue(new Error("It is not your turn."));
    const { onClose } = renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
    await userEvent.click(recruitButton());

    expect(await screen.findByText("It is not your turn.")).toBeInTheDocument();
    expect(within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem")).toHaveLength(1);
    expect(recruitButton()).toBeEnabled();
    expect(onClose).not.toHaveBeenCalled();
  });

  /** The refusal may name a Force that is no longer in the Command. */
  it.each(["adding", "removing"])("clears a refusal on %s a Force", async (change) => {
    vi.mocked(recruitCommand).mockRejectedValue(new Error("It is not your turn."));
    renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
    await userEvent.click(recruitButton());
    expect(await screen.findByText("It is not your turn.")).toBeInTheDocument();

    if (change === "adding") {
      await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
      await userEvent.click(addButton());
    } else {
      await userEvent.click(screen.getByRole("button", { name: "Remove Spearman Company" }));
    }

    await waitFor(() => expect(screen.queryByText("It is not your turn.")).not.toBeInTheDocument());
  });

  /** The server recruits what it was sent, whatever is changed here afterwards. */
  it("cannot be changed or discarded while the Command is being sent", async () => {
    const finishRecruiting = holdRecruiting();
    const { onClose } = renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
    await userEvent.click(recruitButton());

    expect(screen.getByRole("button", { name: "Remove Spearman Company" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Cancel" })).toBeDisabled();
    await userEvent.keyboard("{Escape}");
    expect(screen.queryByText("Discard Command")).not.toBeInTheDocument();
    expect(onClose).not.toHaveBeenCalled();

    finishRecruiting();
    await waitFor(() => expect(onClose).toHaveBeenCalledTimes(1));
  });

  /** A Command still has its hierarchy to settle, so nothing is sent yet. */
  it("draws the Force in Hierarchy under its officers, staying open, when added to a Command", async () => {
    const { onClose } = renderDialog();

    await selectUnit("Spearman");
    chooseFormations(5);
    await userEvent.click(addButton());

    const tree = within(screen.getByRole("list", { name: "Command hierarchy" }));
    expect(tree.getByText("Spearman Platoon")).toBeInTheDocument();
    expect(tree.getByText("Captain")).toBeInTheDocument();
    expect(tree.getAllByText("Lieutenant")).toHaveLength(2);
    expect(screen.getByRole("button", { name: "Recruitment Options" })).toHaveAttribute("aria-expanded", "false");
    expect(recruitCommand).not.toHaveBeenCalled();
    expect(onClose).not.toHaveBeenCalled();
  });

  /** Folding Hierarchy away unmounts the tree, which must not reopen what the player closed. */
  it("collapses a branch into one placeholder, which outlasts a visit to Recruitment Options, and expands it again", async () => {
    renderDialog();

    await selectUnit("Spearman");
    chooseFormations(4);
    await userEvent.click(addButton());
    expect(screen.getAllByText("Company")).toHaveLength(4);

    await userEvent.click(screen.getByRole("button", { name: "Spearman Platoon branch" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));

    expect(screen.getByText("4 Companies")).toBeInTheDocument();
    expect(screen.queryByText("Company")).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Spearman Platoon branch" }));

    expect(screen.getAllByText("Company")).toHaveLength(4);
  });

  it("collapses and expands a whole level at once", async () => {
    renderDialog();

    await selectUnit("Spearman");
    chooseFormations(10);
    await userEvent.click(addButton());

    await userEvent.click(screen.getByRole("button", { name: "Collapse Level 3" }));
    expect(screen.getAllByText("4 Companies")).toHaveLength(2);

    await userEvent.click(screen.getByRole("button", { name: "Collapse Level 1" }));

    expect(screen.getByText("3 Lieutenants")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Expand Level 3" })).toBeDisabled();

    await userEvent.click(screen.getByRole("button", { name: "Expand Level 1" }));
    await userEvent.click(screen.getByRole("button", { name: "Expand Level 3" }));

    expect(screen.getAllByText("Company")).toHaveLength(10);
  });

  it("keeps a level collapsed for a Force added later", async () => {
    renderDialog();

    await selectUnit("Spearman");
    chooseFormations(5);
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Collapse Level 3" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(addButton());

    expect(screen.queryByText("Company")).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Expand Level 3" })).toBeEnabled();
  });

  /** A Command is built from several units, so filtering afresh for each would be tedious. */
  it("keeps the filters after a Recruit", async () => {
    renderDialog();

    await userEvent.click(screen.getByRole("radio", { name: "Land" }));
    await userEvent.type(screen.getByRole("searchbox", { name: "Search units" }), "spear");
    await selectUnit("Spearman");
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));

    expect(screen.getByRole("searchbox", { name: "Search units" })).toHaveValue("spear");
    expect(screen.getByRole("radio", { name: "Land" })).toBeChecked();
  });

  /** Escape in the question answers the question; it must not also close the dialog behind it. */
  it("asks before discarding a Command with Forces in it", async () => {
    const { onClose } = renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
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
    renderDialog();

    await userEvent.click(await screen.findByRole("button", { name: "Spearman" }));

    expect(screen.getByText("Loading your military organisation…")).toBeInTheDocument();
  });

  /** The footer stays put as Hierarchy opens, so a double click would otherwise recruit the same Force twice. */
  it("cannot recruit again until the player leaves Hierarchy", async () => {
    renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
    expect(addButton()).toBeDisabled();

    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    expect(addButton()).toBeEnabled();
  });

  /** Selecting the same unit twice means two Forces, not one replaced or topped up. */
  it("adds another Force to Hierarchy with each Recruit", async () => {
    renderDialog();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    await selectUnit("Bowman");
    await userEvent.click(addButton());

    const tree = within(screen.getByRole("list", { name: "Command hierarchy" }));
    expect(tree.getAllByText("Spearman Company")).toHaveLength(2);
    expect(tree.getAllByText("Bowman Company")).toHaveLength(1);
  });

  it("lists the Forces above the tree in the order they were added", async () => {
    renderDialog();

    for (const name of ["Spearman", "Bowman", "Warrior"]) {
      await selectUnit(name);
      await userEvent.click(addButton());
      await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    }

    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));

    const cards = within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem");
    expect(cards.map((card) => card.textContent)).toEqual(["Spearman Company10", "Bowman Company5", "Warrior Company10"]);
  });

  it("removes only the Force whose card was used", async () => {
    renderDialog();

    await selectUnit("Spearman");
    chooseFormations(5);
    await userEvent.click(addButton());
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));
    chooseFormations(3);
    await userEvent.click(addButton());

    await userEvent.click(screen.getAllByRole("button", { name: "Remove Spearman Platoon" })[0]);

    const cards = within(screen.getByRole("list", { name: "Forces in this Command" })).getAllByRole("listitem");
    expect(cards.map((card) => card.textContent)).toEqual(["Spearman Platoon30"]);
    expect(screen.getAllByText("Company")).toHaveLength(3);
  });

  /** The button goes with its card; were focus lost with it, Escape would close the Settlement Manager beneath as well. */
  it("still answers Escape itself after the last Force is removed", async () => {
    const { onClose } = renderDialog();
    const onWindowKeyDown = vi.fn();

    await selectUnit("Spearman");
    await userEvent.click(addButton());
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
    renderDialog();

    await userEvent.click(await screen.findByRole("button", { name: "Spearman" }));
    expect(within(screen.getByRole("complementary", { name: "Unit information" })).getByRole("heading", { name: "Spearman" })).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Hierarchy" }));
    await userEvent.click(screen.getByRole("button", { name: "Recruitment Options" }));

    expect(within(screen.getByRole("complementary", { name: "Unit information" })).getByRole("heading", { name: "Spearman" })).toBeInTheDocument();
  });
});
