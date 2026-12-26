import { createRef } from "react";
import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import type { OfficerRank } from "../militaryApi";
import type { MilitaryPageHandle } from "../militaryPage";
import OfficerClassPage from "../OfficerClassPage";

const { getOfficerRanks, saveOfficerRanks } = vi.hoisted(() => ({ getOfficerRanks: vi.fn(), saveOfficerRanks: vi.fn() }));

vi.mock("../militaryApi", () => ({ getOfficerRanks, saveOfficerRanks }));

const DOMAINS = ["Land", "Air", "Water", "BelowWater"] as const;
const TITLES = ["Lieutenant", "Captain", "Major", "Colonel", "Major General", "General"];

// Every domain, every level; the lowest levels unlocked and in use.
function serverRanks(): OfficerRank[] {
  return DOMAINS.flatMap((movementDomain) =>
    TITLES.map((title, index) => ({
      movementDomain,
      level: index + 1,
      title: movementDomain === "Water" && index === 2 ? "Commander" : title,
      maxSoldiers: 100 * (index + 1),
      maxAttachedSpecialists: index,
      inUse: index < 3,
      isUnlocked: index < 3,
      unlockingTechnologyNames: [],
    })),
  );
}

async function renderPage() {
  const ref = createRef<MilitaryPageHandle>();
  render(<OfficerClassPage ref={ref} />);
  await screen.findByLabelText("In use, level 1");
  return ref;
}

beforeEach(() => {
  getOfficerRanks.mockReset().mockResolvedValue(serverRanks());
  saveOfficerRanks.mockReset().mockResolvedValue(undefined);
});

describe("toggling a level's In Use box", () => {
  it("leaves the title in place on untick, because the lock governs availability and not naming", async () => {
    await renderPage();

    await userEvent.click(screen.getByLabelText("In use, level 2"));

    expect(screen.getByLabelText("In use, level 2")).not.toBeChecked();
    expect(screen.getByLabelText("Rank title, level 2")).toHaveValue("Captain");
  });

  it("clears the in-use flag on every level above it too, so the in-use levels stay a gapless run", async () => {
    await renderPage();

    await userEvent.click(screen.getByLabelText("In use, level 2"));

    expect(screen.getByLabelText("In use, level 3")).not.toBeChecked();
    expect(screen.getByLabelText("In use, level 1")).toBeChecked();
  });

  it("ticking a level also ticks the unlocked levels below it, so the in-use set stays a gapless run the server will accept", async () => {
    getOfficerRanks.mockResolvedValue(serverRanks().map((rank) => ({ ...rank, inUse: rank.level === 1 })));
    await renderPage();

    await userEvent.click(screen.getByLabelText("In use, level 3"));

    expect(screen.getByLabelText("In use, level 1")).toBeChecked();
    expect(screen.getByLabelText("In use, level 2")).toBeChecked();
    expect(screen.getByLabelText("In use, level 3")).toBeChecked();
  });

  it("cannot tick an unlocked level above a locked one, so the page never composes a gapped in-use set", async () => {
    getOfficerRanks.mockResolvedValue(
      serverRanks().map((rank) => ({ ...rank, inUse: rank.level === 1, isUnlocked: rank.level !== 2 && rank.level <= 3 })),
    );
    await renderPage();

    await userEvent.click(screen.getByLabelText("In use, level 3"));

    expect(screen.getByLabelText("In use, level 3")).not.toBeChecked();
    expect(screen.getByLabelText("In use, level 2")).not.toBeChecked();
  });

  it("keeps the domain's own title on re-tick and leaves the Land ladder alone, so a toggle hits only the selected domain", async () => {
    await renderPage();
    await userEvent.click(screen.getByRole("button", { name: "Water" }));

    await userEvent.click(screen.getByLabelText("In use, level 3"));
    await userEvent.click(screen.getByLabelText("In use, level 3"));
    expect(screen.getByLabelText("Rank title, level 3")).toHaveValue("Commander");

    await userEvent.click(screen.getByLabelText("In use, level 2"));
    await userEvent.click(screen.getByRole("button", { name: "Land" }));

    expect(screen.getByLabelText("In use, level 2")).toBeChecked();
    expect(screen.getByLabelText("In use, level 3")).toBeChecked();
    expect(screen.getByLabelText("Rank title, level 3")).toHaveValue("Major");
  });
});

describe("the tooltips", () => {
  function lockRank(level: number, unlockingTechnologyNames: string[]) {
    getOfficerRanks.mockResolvedValue(
      serverRanks().map((rank) => (rank.level === level ? { ...rank, inUse: false, isUnlocked: false, unlockingTechnologyNames } : rank)),
    );
  }

  it.each([
    ["names the technology that unlocks the rank", ["Tribal Warfare"], "Discover Tribal Warfare to unlock this rank."],
    ["offers a choice when any of several would do", ["Tribal Warfare", "Standing Military"], "Discover Tribal Warfare or Standing Military to unlock this rank."],
    ["admits when nothing unlocks the rank, rather than sending the player looking", [], "This rank can't be unlocked yet."],
  ])("on the padlock %s", async (_behaviour, technologyNames, expected) => {
    lockRank(3, technologyNames);
    await renderPage();

    await userEvent.hover(screen.getByLabelText("Locked, level 3"));

    expect(screen.getByRole("tooltip")).toHaveTextContent(expected);
  });

  it("stays silent on a locked level 1, which no technology unlocks but which is never out of reach", async () => {
    lockRank(1, []);
    await renderPage();

    await userEvent.hover(screen.getByLabelText("Locked, level 1"));

    expect(screen.queryByRole("tooltip")).toBeNull();
  });

  it("stays silent on the padlocks when the ranks failed to load, since what unlocks them is unknown", async () => {
    getOfficerRanks.mockRejectedValue(new Error("offline"));
    await renderPage();

    await userEvent.hover(screen.getByLabelText("Locked, level 3"));

    expect(screen.queryByRole("tooltip")).toBeNull();
  });

  it("explains a disabled In Use box on an unlocked rank above a locked one, which has no padlock to explain it", async () => {
    lockRank(2, ["Tribal Warfare"]);
    await renderPage();

    await userEvent.hover(screen.getByLabelText("In use, level 3"));

    expect(screen.getByRole("tooltip")).toHaveTextContent("Unlock the ranks below this one first.");
  });
});

describe("before the ranks have loaded", () => {
  it("renders every level locked, so a table that failed to load is never editable", async () => {
    getOfficerRanks.mockRejectedValue(new Error("offline"));
    await renderPage();

    expect(screen.getByLabelText("In use, level 2")).toBeDisabled();
    expect(screen.getByLabelText("Locked, level 2")).toBeInTheDocument();
    expect(screen.getAllByLabelText(/^Locked, level /)).toHaveLength(6);
  });
});

describe("saving", () => {
  it("sends only the four members the server accepts, because it owns the caps and ignores anything else", async () => {
    const ref = await renderPage();

    await ref.current!.save();

    const sent = saveOfficerRanks.mock.calls[0][0] as Record<string, unknown>[];
    expect(sent).toHaveLength(24);
    expect(Object.keys(sent[0]).sort()).toEqual(["inUse", "level", "movementDomain", "title"]);
    expect(sent[1]).toEqual({ movementDomain: "Land", level: 2, title: "Captain", inUse: true });
  });

  it("sends only the rows the server returned, because it refuses a (domain, level) with no stored row", async () => {
    getOfficerRanks.mockResolvedValue(serverRanks().filter((rank) => rank.movementDomain === "Land" && rank.level <= 3));
    const ref = await renderPage();

    await ref.current!.save();

    const sent = saveOfficerRanks.mock.calls[0][0] as { movementDomain: string; level: number }[];
    expect(sent.map((rank) => `${rank.movementDomain}:${rank.level}`)).toEqual(["Land:1", "Land:2", "Land:3"]);
  });

  it("posts nothing and surfaces the load error when the ranks failed to load, rather than sending an all-false payload", async () => {
    getOfficerRanks.mockRejectedValue(new Error("offline"));
    const ref = await renderPage();

    await expect(ref.current!.save()).rejects.toThrow();

    expect(saveOfficerRanks).not.toHaveBeenCalled();
    expect(await screen.findByText("Could not load officer ranks.")).toBeInTheDocument();
  });

  it("sends the unticked cascade as a gapless run, because that is the only shape the server accepts", async () => {
    const ref = await renderPage();
    await userEvent.click(screen.getByLabelText("In use, level 2"));

    await ref.current!.save();

    const sent = saveOfficerRanks.mock.calls[0][0] as { movementDomain: string; inUse: boolean }[];
    const landInUse = sent.filter((rank) => rank.movementDomain === "Land").map((rank) => rank.inUse);
    expect(landInUse).toEqual([true, false, false, false, false, false]);
    const airInUse = sent.filter((rank) => rank.movementDomain === "Air").map((rank) => rank.inUse);
    expect(airInUse).toEqual([true, true, true, false, false, false]);
  });
});
