import { render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";

import GarrisonPage from "../GarrisonPage";

describe("GarrisonPage", () => {
  /** The forces already guarding the settlement lead the page; training more follows. */
  it("puts On Guard above Train Forces", () => {
    render(<GarrisonPage />);

    const onGuard = screen.getByRole("region", { name: "On Guard" });
    const trainForces = screen.getByRole("region", { name: "Train Forces" });

    expect(onGuard.compareDocumentPosition(trainForces) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  /** Each folds on its own, so the player can hide one without losing the other. */
  it("folds each section independently", async () => {
    render(<GarrisonPage />);

    await userEvent.click(screen.getByRole("button", { name: "On Guard" }));

    expect(screen.getByRole("button", { name: "On Guard" })).toHaveAttribute("aria-expanded", "false");
    expect(screen.getByRole("button", { name: "Train Forces" })).toHaveAttribute("aria-expanded", "true");
  });
});
