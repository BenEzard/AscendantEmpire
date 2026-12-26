import { render, screen } from "@testing-library/react";

import MilitaryOrganisationTable from "../MilitaryOrganisationTable";
import type { MilitaryOrganisationRow } from "../militaryOrganisationRows";

const TITLES = ["Lieutenant", "Captain"];

const ROWS: MilitaryOrganisationRow[] = [
  { inUse: true, name: "Company", namePlural: "Companies", multiplier: 10 },
  { inUse: true, name: "Platoon", namePlural: "Platoons", multiplier: 5 },
  { inUse: false, name: "", namePlural: "", multiplier: "" },
  { inUse: false, name: "", namePlural: "", multiplier: "" },
  { inUse: false, name: "", namePlural: "", multiplier: "" },
];

function renderTable(rankMaxSoldiers: (number | null)[], rankTitles: string[] = TITLES) {
  render(
    <MilitaryOrganisationTable
      rows={ROWS}
      maxTiers={5}
      rankTitles={rankTitles}
      rankMaxSoldiers={rankMaxSoldiers}
      movementDomain="Land"
      onChangeRow={vi.fn()}
      onToggleInUse={vi.fn()}
    />,
  );
}

describe("the Troops cell", () => {
  it("shows each tier's rank ceiling beside its compounded size, so the limit is visible before saving", () => {
    renderTable([44, 10000]);

    expect(screen.getByLabelText("Troops, tier 2")).toHaveTextContent("50 / 10,000");
  });

  it("flags a tier past its ceiling, because the server refuses that save", () => {
    renderTable([44, 20]);

    expect(screen.getByLabelText("Troops, tier 2")).toHaveAttribute("aria-invalid", "true");
    expect(screen.getByLabelText("Troops, tier 1")).not.toHaveAttribute("aria-invalid", "true");
  });

  it("flags a tier a single troop past its ceiling, so the bound is no looser than the server's", () => {
    renderTable([44, 49]);

    expect(screen.getByLabelText("Troops, tier 2")).toHaveAttribute("aria-invalid", "true");
  });

  it("leaves a tier exactly at its ceiling unflagged, matching the server's inclusive bound", () => {
    renderTable([44, 50]);

    expect(screen.getByLabelText("Troops, tier 2")).not.toHaveAttribute("aria-invalid", "true");
  });

  it("shows a size with no ceiling for a tag with no movement domain, which is unconstrained", () => {
    renderTable([], []);

    expect(screen.getByLabelText("Troops, tier 1")).toHaveTextContent(/^10$/);
    expect(screen.getByLabelText("Troops, tier 1")).not.toHaveTextContent("/");
    expect(screen.getByLabelText("Troops, tier 1")).not.toHaveAttribute("aria-invalid", "true");
  });

  it("shows a size with no slash and never flags it when the top rank's ceiling is null", () => {
    renderTable([44, null]);

    expect(screen.getByLabelText("Troops, tier 2")).toHaveTextContent(/^50$/);
    expect(screen.getByLabelText("Troops, tier 2")).not.toHaveTextContent("/");
    expect(screen.getByLabelText("Troops, tier 2")).not.toHaveAttribute("aria-invalid", "true");
  });
});
