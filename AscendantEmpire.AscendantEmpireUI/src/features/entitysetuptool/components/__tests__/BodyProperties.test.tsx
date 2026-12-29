// Tests for BodyProperties — the movement class picker, which only a Land body may use.

import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import BodyProperties from "../sections/properties/BodyProperties";
import { createEmptyBody, type UnitComponentBody } from "@/features/unitdesign/types/UnitComponent";

function renderBody(overrides: Partial<UnitComponentBody> = {}) {
  const onChange = vi.fn();

  render(<BodyProperties body={{ ...createEmptyBody(), ...overrides }} onChange={onChange} />);

  return { onChange, user: userEvent.setup() };
}

describe("BodyProperties movement class", () => {
  it("starts a new Land body unset and emits the chosen class", async () => {
    const { onChange, user } = renderBody();
    const picker = screen.getByRole("combobox", { name: "Movement Class" });

    expect(picker).toHaveValue("");

    await user.selectOptions(picker, "Mounted");

    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ movementClass: "Mounted" }));
  });

  it("clears the class when the body leaves Land, since the backend refuses one elsewhere", async () => {
    const { onChange, user } = renderBody({ movementClass: "Wheeled" });

    await user.click(screen.getByRole("radio", { name: "Water" }));

    expect(onChange).toHaveBeenCalledWith(expect.objectContaining({ movementDomain: "Water", movementClass: null }));
  });

  it("hides the picker for a body that does not move on land", () => {
    renderBody({ movementDomain: "Water" });

    expect(screen.queryByRole("combobox", { name: "Movement Class" })).not.toBeInTheDocument();
  });
});
