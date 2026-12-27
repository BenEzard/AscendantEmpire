import { render, screen, within } from "@testing-library/react";

import { createEmptyDamageProfile } from "@/features/unitdesign/types/UnitComponent";

import UnitTemplateInformation from "../UnitTemplateInformation";
import { toUnlockedUnitTemplates } from "../unitTemplates";
import { templateSummary } from "./unitTemplateFixtures";

describe("UnitTemplateInformation", () => {
  it("shows the unit's description", () => {
    const [template] = toUnlockedUnitTemplates([{ ...templateSummary(1, "Spearman"), description: "Holds the line." }]);

    render(<UnitTemplateInformation template={template} />);

    expect(screen.getByText("Holds the line.")).toBeInTheDocument();
  });

  /** Each pair is two bare numbers, so their order is all that tells them apart. */
  it("pairs power with weight, campaign with battle movement, and detection with visibility, in that order", () => {
    const [template] = toUnlockedUnitTemplates([
      templateSummary(1, "Spearman", {
        power: 8000,
        totalWeight: 5000,
        campaignMovementPoints: 2000,
        battlefieldMovementPoints: 7000,
        totalDetection: 3000,
        totalVisibility: 4000,
      }),
    ]);

    render(<UnitTemplateInformation template={template} />);

    expect(screen.getByText("Power / Weight").closest("div")).toHaveTextContent("8 / 5");
    expect(screen.getByText("Movement C / B").closest("div")).toHaveTextContent("2 / 7");
    expect(screen.getByText("Detection / Visibility").closest("div")).toHaveTextContent("3 / 4");
    expect(screen.getByRole("img", { name: /campaign.*battle/is })).toBeInTheDocument();
  });

  /** The two profiles share a shape, so swapping them would otherwise go unnoticed. */
  it("sets attack beside resistance for each damage type", () => {
    const [template] = toUnlockedUnitTemplates([
      templateSummary(1, "Spearman", {
        attack: { ...createEmptyDamageProfile(), pierce: 4000 },
        resistance: { ...createEmptyDamageProfile(), pierce: 1500 },
      }),
    ]);

    render(<UnitTemplateInformation template={template} />);

    expect(screen.getAllByRole("columnheader").map((header) => header.textContent)).toEqual(["Damage Type", "Attack", "Defence"]);
    const pierce = screen.getByRole("row", { name: /^Pierce/ });
    expect(within(pierce).getAllByRole("cell").map((cell) => cell.textContent)).toEqual(["4", "1.5"]);
  });

  it("lists only the damage types the unit deals or resists", () => {
    const [template] = toUnlockedUnitTemplates([
      templateSummary(1, "Spearman", {
        attack: { ...createEmptyDamageProfile(), pierce: 4000 },
        resistance: { ...createEmptyDamageProfile(), burn: 1500 },
      }),
    ]);

    render(<UnitTemplateInformation template={template} />);

    expect(screen.getAllByRole("rowheader").map((header) => header.textContent)).toEqual(["Pierce", "Burn"]);
  });

  it("leaves the damage table out for a unit that neither deals nor resists any", () => {
    const [template] = toUnlockedUnitTemplates([templateSummary(1, "Settler")]);

    render(<UnitTemplateInformation template={template} />);

    expect(screen.queryByRole("table")).not.toBeInTheDocument();
  });
});
