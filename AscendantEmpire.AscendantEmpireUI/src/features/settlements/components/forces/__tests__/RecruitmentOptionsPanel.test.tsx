import { fireEvent, render, screen } from "@testing-library/react";

import RecruitmentOptionsPanel from "../RecruitmentOptionsPanel";
import { NO_UNIT_TEMPLATE_FILTER } from "../unitTemplates";

function renderPanel(forceSizes: readonly number[]) {
  const onTroopsChange = vi.fn();

  render(
    <RecruitmentOptionsPanel
      templates={[]}
      filter={NO_UNIT_TEMPLATE_FILTER}
      onFilterChange={vi.fn()}
      selectedTemplateId={null}
      onSelect={vi.fn()}
      forceSizes={forceSizes}
      troops={forceSizes[0] ?? 0}
      onTroopsChange={onTroopsChange}
      onConfirm={vi.fn()}
      sizingError={null}
      sizingHint={null}
    />,
  );

  return { onTroopsChange };
}

describe("RecruitmentOptionsPanel", () => {
  it("cannot be sized or confirmed while there are no sizes to choose from", () => {
    renderPanel([]);

    expect(screen.getByRole("slider", { name: "Troops" })).toBeDisabled();
    expect(screen.getByRole("button", { name: "Select" })).toBeDisabled();
  });

  /** The slider moves in notches, so passing its position on unconverted would recruit a handful of troops. */
  it("reports the size chosen, not its place on the slider", () => {
    const { onTroopsChange } = renderPanel([3, 7, 20]);

    fireEvent.change(screen.getByRole("slider", { name: "Troops" }), { target: { value: "2" } });

    expect(onTroopsChange).toHaveBeenCalledExactlyOnceWith(20);
  });
});
