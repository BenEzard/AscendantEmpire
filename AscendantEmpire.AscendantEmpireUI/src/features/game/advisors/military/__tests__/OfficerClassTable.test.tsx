import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import OfficerClassTable from "../OfficerClassTable";
import type { OfficerRow } from "../officerRows";

const TITLES = ["Lieutenant", "Captain", "Major", "Colonel", "Major General", "General"];

// By default the lowest levels are unlocked and the rest locked, and level 1 is in use, as the server always sends it.
function row(level: number, overrides: Partial<OfficerRow> = {}): OfficerRow {
  return {
    inUse: level === 1,
    isUnlocked: level <= 2,
    unlockingTechnologyNames: [],
    title: TITLES[level - 1],
    maxSoldiers: level === 4 ? 10000 : level === 6 ? "" : level * 11,
    maxSpecialists: level,
    ...overrides,
  };
}

function renderTable(rows: OfficerRow[] = [1, 2, 3, 4, 5, 6].map((level) => row(level)), onToggleInUse = vi.fn(), onChangeRow = vi.fn()) {
  render(<OfficerClassTable rows={rows} movementDomain="Land" onChangeRow={onChangeRow} onToggleInUse={onToggleInUse} />);
  return { onToggleInUse, onChangeRow };
}

describe("the In Use checkbox", () => {
  it("is disabled on a locked level, so the player cannot tick what the server would reject", () => {
    renderTable();

    expect(screen.getByLabelText("In use, level 3")).toBeDisabled();
  });

  it("is enabled on an unlocked level, because choosing among unlocked levels is the player's job", () => {
    renderTable();

    expect(screen.getByLabelText("In use, level 2")).toBeEnabled();
  });

  it("stays disabled on level 1 even when it is unlocked, because the in-use set may never be emptied", () => {
    renderTable();

    expect(screen.getByLabelText("In use, level 1")).toBeDisabled();
  });

  it("is disabled on an unlocked level above a locked one, because the in-use run could not reach it and the server would refuse the gap", () => {
    renderTable([1, 2, 3, 4, 5, 6].map((level) => row(level, { isUnlocked: level === 1 || level === 3 })));

    expect(screen.getByLabelText("In use, level 3")).toBeDisabled();
  });

  it("reports a tick for an unlocked level that is off", async () => {
    const { onToggleInUse } = renderTable();

    await userEvent.click(screen.getByLabelText("In use, level 2"));

    expect(onToggleInUse).toHaveBeenCalledWith(1, true);
  });

  it("reports an untick for an unlocked level that is on, so the handler is not always told true", async () => {
    const { onToggleInUse } = renderTable([1, 2, 3, 4, 5, 6].map((level) => row(level, { inUse: level <= 2 })));

    await userEvent.click(screen.getByLabelText("In use, level 2"));

    expect(onToggleInUse).toHaveBeenCalledWith(1, false);
  });
});

describe("the rows", () => {
  it("renders every level even when only the first is in use, so the player can see what is still locked", () => {
    renderTable();

    expect(screen.getAllByLabelText(/^In use, level /)).toHaveLength(6);
  });

  it("marks only the locked levels with a padlock, giving the lock state a non-visual label", () => {
    renderTable();

    expect(screen.queryByLabelText("Locked, level 2")).toBeNull();
    expect(screen.getByLabelText("Locked, level 3")).toBeInTheDocument();
  });

  it("renders Max Troops as text rather than an input, because the server owns the cap", () => {
    renderTable();

    expect(screen.getByText("11")).toBeInTheDocument();
    expect(screen.queryByDisplayValue("11")).toBeNull();
  });

  it("groups thousands in a large ceiling and shows a dash for the top rank's missing one, as the server sends it", () => {
    renderTable();

    expect(screen.getByText("10,000")).toBeInTheDocument();
    expect(screen.getByText("—")).toBeInTheDocument();
  });

  it("shows a locked level's title as text rather than an input, so it cannot be edited", () => {
    renderTable();

    expect(screen.queryByLabelText("Rank title, level 3")).toBeNull();
    expect(screen.getByText("Major")).toBeInTheDocument();
  });

  it("keeps the title editable on an unlocked level that is not in use, so unticking never forfeits it", () => {
    renderTable();

    expect(screen.getByLabelText("Rank title, level 2")).toHaveValue("Captain");
  });
});
