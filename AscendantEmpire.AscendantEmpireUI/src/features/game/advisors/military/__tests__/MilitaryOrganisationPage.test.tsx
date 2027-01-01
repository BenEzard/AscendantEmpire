import { act, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import type { OrganisationStructure, OrganisationTag } from "../militaryApi";
import MilitaryAdvisorDialog from "../MilitaryAdvisorDialog";

const { getOfficerRanks, saveOfficerRanks, getOrganisationTags, getOrganisationStructure, saveOrganisationStructure } = vi.hoisted(() => ({
  getOfficerRanks: vi.fn(),
  saveOfficerRanks: vi.fn(),
  getOrganisationTags: vi.fn(),
  getOrganisationStructure: vi.fn(),
  saveOrganisationStructure: vi.fn(),
}));

vi.mock("../militaryApi", () => ({ getOfficerRanks, saveOfficerRanks, getOrganisationTags, getOrganisationStructure, saveOrganisationStructure }));

function makeTag(id: number, displayName: string): OrganisationTag {
  return {
    id,
    code: displayName.toUpperCase(),
    displayName,
    movementDomain: "Land",
    leadershipModel: "Commissioned",
    unledBaseSize: null,
    unledDefaultSize: null,
    unledMaxSize: null,
    countsTowardsCommandLimit: true,
  };
}

function makeStructure(tagId: number, tierName: string, namePlural: string | null = null): OrganisationStructure {
  return {
    tagId,
    tagCode: "",
    tagDisplayName: "",
    movementDomain: "Land",
    maxTiers: 3,
    rankTitles: ["Lieutenant", "Captain", "Major"],
    rankMaxSoldiers: [100, 200, null],
    isDefault: false,
    tiers: [{ tierIndex: 1, name: tierName, namePlural, multiplier: 10 }],
  };
}

/** Opens the page in its dialog, which owns the Save button and the footer message. */
async function openPage() {
  render(<MilitaryAdvisorDialog show onClose={vi.fn()} />);
  await userEvent.click(screen.getByRole("button", { name: "Military Organisation" }));
  await screen.findByRole("button", { name: "Artillery" });
}

async function selectGroup(name: string) {
  await userEvent.click(screen.getByRole("button", { name }));
  return screen.findByLabelText("Tier name, tier 1");
}

async function clickSave() {
  await userEvent.click(screen.getByRole("button", { name: "Save" }));
  // The button reads "Saving…" until every page's save has settled.
  await screen.findByRole("button", { name: "Save" });
}

beforeEach(() => {
  getOfficerRanks.mockReset().mockResolvedValue([]);
  saveOfficerRanks.mockReset().mockResolvedValue(undefined);
  getOrganisationTags.mockReset().mockResolvedValue([makeTag(1, "Artillery"), makeTag(2, "Infantry")]);
  getOrganisationStructure.mockReset().mockImplementation(async (tagId: number) => makeStructure(tagId, tagId === 1 ? "Battery" : "Platoon"));
  saveOrganisationStructure.mockReset().mockResolvedValue(undefined);
});

describe("the organisation group list", () => {
  it("narrows to the groups whose display name matches the search", async () => {
    await openPage();

    await userEvent.type(screen.getByLabelText("Search organisation groups"), "inf");

    expect(screen.getByRole("button", { name: "Infantry" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Artillery" })).not.toBeInTheDocument();
  });

  it("loads the picked group's structure and marks the group as selected", async () => {
    await openPage();

    expect(await selectGroup("Infantry")).toHaveValue("Platoon");
    expect(screen.getByRole("button", { name: "Infantry" })).toHaveAttribute("aria-pressed", "true");
  });
});

describe("the tier plural", () => {
  it("follows the tier name until the player types their own, which a later rename leaves alone", async () => {
    await openPage();
    const name = await selectGroup("Artillery");
    const plural = screen.getByLabelText("Tier plural, tier 1");
    expect(plural).toHaveValue("Batteries");

    await userEvent.clear(name);
    await userEvent.type(name, "Troop");
    expect(plural).toHaveValue("Troops");

    await userEvent.type(plural, "!");
    await userEvent.type(name, "er");
    expect(plural).toHaveValue("Troops!");
  });

  it("shows the saved plural rather than the automatic one", async () => {
    getOrganisationStructure.mockResolvedValue(makeStructure(1, "Battery", "Guns"));
    await openPage();
    await selectGroup("Artillery");

    expect(screen.getByLabelText("Tier plural, tier 1")).toHaveValue("Guns");
  });

  it("is filled in along with the name when a tier is turned on", async () => {
    await openPage();
    await selectGroup("Artillery");

    await userEvent.click(screen.getByLabelText("In use, tier 2"));

    expect(screen.getByLabelText("Tier name, tier 2")).toHaveValue("Platoon");
    expect(screen.getByLabelText("Tier plural, tier 2")).toHaveValue("Platoons");
  });

  it("saves and then shows the automatic plural when left blank, because the server refuses a blank", async () => {
    await openPage();
    await selectGroup("Artillery");
    await userEvent.clear(screen.getByLabelText("Tier plural, tier 1"));

    await clickSave();

    expect(saveOrganisationStructure).toHaveBeenCalledWith(1, [{ tierIndex: 1, name: "Battery", namePlural: "Batteries", multiplier: 10 }]);
    expect(screen.getByLabelText("Tier plural, tier 1")).toHaveValue("Batteries");
  });
});

describe("tiers over their rank's limit", () => {
  it("are all listed in the dialog's footer, which clears once the numbers are valid again", async () => {
    await openPage();
    await selectGroup("Artillery");
    await userEvent.click(screen.getByLabelText("In use, tier 2"));
    await userEvent.type(screen.getByLabelText("Fan-out, tier 2"), "2");
    expect(screen.getByRole("status")).toBeEmptyDOMElement();

    await userEvent.type(screen.getByLabelText("Base troops, tier 1"), "1");
    expect(screen.getByRole("status")).toHaveTextContent(
      "Artillery: tier 1 has 101 troops (maximum 100), tier 2 has 202 troops (maximum 200).",
    );

    await userEvent.type(screen.getByLabelText("Base troops, tier 1"), "{Backspace}");
    expect(screen.getByRole("status")).toBeEmptyDOMElement();
  });
});

describe("saving several edited groups", () => {
  async function editBothGroups() {
    await openPage();
    await userEvent.type(await selectGroup("Infantry"), "s");
    await userEvent.type(await selectGroup("Artillery"), "!");
  }

  it("shows a group's unsaved edits again when the player returns to it", async () => {
    await editBothGroups();

    expect(await selectGroup("Infantry")).toHaveValue("Platoons");
  });

  it("saves every edited group, not only the one on screen, and doesn't send them again on the next save", async () => {
    await editBothGroups();

    await clickSave();

    expect(saveOrganisationStructure).toHaveBeenCalledTimes(2);
    expect(saveOrganisationStructure).toHaveBeenCalledWith(1, [{ tierIndex: 1, name: "Battery!", namePlural: "Battery!s", multiplier: 10 }]);
    expect(saveOrganisationStructure).toHaveBeenCalledWith(2, [{ tierIndex: 1, name: "Platoons", namePlural: "Platoons", multiplier: 10 }]);
    expect(screen.getByLabelText("Tier name, tier 1")).toHaveValue("Battery!");

    await clickSave();

    expect(saveOrganisationStructure).toHaveBeenCalledTimes(2);
  });

  it("names the group the server refused and why, and keeps its edits, so the player can find and fix it", async () => {
    await editBothGroups();
    saveOrganisationStructure.mockImplementation(async (tagId: number) => {
      if (tagId === 2) {
        throw Object.assign(new Error("Request failed"), { isAxiosError: true, response: { data: { errors: ["Tier 1 has no name."] } } });
      }
    });

    await clickSave();

    expect(screen.getByText("Could not save Infantry: Tier 1 has no name.")).toBeInTheDocument();
    expect(await selectGroup("Infantry")).toHaveValue("Platoons");
  });

  it("leaves a group that was only viewed unsaved, so an untouched default stays a default", async () => {
    await openPage();
    await selectGroup("Infantry");

    await clickSave();

    expect(saveOrganisationStructure).not.toHaveBeenCalled();
  });
});

describe("a structure that is slow to load", () => {
  function delayNextStructure() {
    let respond: (structure: OrganisationStructure) => void = () => {};
    getOrganisationStructure.mockImplementationOnce(() => new Promise((resolve) => (respond = resolve)));
    return (structure: OrganisationStructure) => act(async () => respond(structure));
  }

  it("is ignored once the player has moved to another group", async () => {
    const respond = delayNextStructure();
    await openPage();
    await userEvent.click(screen.getByRole("button", { name: "Artillery" }));
    await selectGroup("Infantry");

    await respond(makeStructure(1, "Battery"));

    expect(screen.getByLabelText("Tier name, tier 1")).toHaveValue("Platoon");
  });

  it("doesn't bring back the old values when the group is saved before it arrives", async () => {
    await openPage();
    await userEvent.type(await selectGroup("Artillery"), "!");
    await selectGroup("Infantry");
    const respond = delayNextStructure();
    await userEvent.click(screen.getByRole("button", { name: "Artillery" }));

    await clickSave();
    getOrganisationStructure.mockResolvedValue(makeStructure(1, "Battery!"));
    await respond(makeStructure(1, "Battery"));

    expect(await screen.findByLabelText("Tier name, tier 1")).toHaveValue("Battery!");
  });
});
