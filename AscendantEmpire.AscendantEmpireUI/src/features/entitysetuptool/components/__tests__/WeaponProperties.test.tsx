// Tests for WeaponProperties — the trajectory picker, which only a ranged weapon may use.

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import WeaponProperties from "../sections/properties/WeaponProperties";
import { createEmptyWeapon, type UnitComponentWeapon, type WeaponTrajectory } from "@/features/unitdesign/types/UnitComponent";

function renderWeapon(overrides: Partial<UnitComponentWeapon> = {}) {
  const onChange = vi.fn();

  render(<WeaponProperties weapon={{ ...createEmptyWeapon(), ...overrides }} onChange={onChange} assets={[]} />);

  return { onChange, user: userEvent.setup() };
}

describe("WeaponProperties trajectory", () => {
  it.each<{ change: string; from: number; key: string; before: WeaponTrajectory | null; after: WeaponTrajectory | null }>([
    { change: "preselects direct fire when a melee weapon becomes ranged", from: 1, key: "{ArrowRight}", before: null, after: "DirectFire" },
    { change: "keeps the choice while the weapon stays ranged", from: 3, key: "{ArrowLeft}", before: "Arcing", after: "Arcing" },
    { change: "clears the choice when a ranged weapon becomes melee", from: 2, key: "{ArrowLeft}", before: "Arcing", after: null },
  ])("$change", async ({ from, key, before, after }) => {
    const { onChange, user } = renderWeapon({ maximumRange: from, trajectory: before });

    screen.getByRole("slider", { name: "Range maximum" }).focus();
    await user.keyboard(key);

    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ trajectory: after }));
  });

  it("emits the chosen trajectory", async () => {
    const { onChange, user } = renderWeapon({ maximumRange: 2, trajectory: "DirectFire" });

    await user.selectOptions(screen.getByRole("combobox", { name: "Trajectory" }), "Arcing");

    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ trajectory: "Arcing" }));
  });

  it("hides the picker for a melee weapon", () => {
    renderWeapon({ maximumRange: 1 });

    expect(screen.queryByRole("combobox", { name: "Trajectory" })).not.toBeInTheDocument();
  });
});
