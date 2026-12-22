import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { AxiosError, type AxiosResponse } from "axios";

import DomesticAdvisorDialog from "../DomesticAdvisorDialog";
import type { Edicts } from "../domesticApi";

const { getEdicts, saveEdicts } = vi.hoisted(() => ({ getEdicts: vi.fn(), saveEdicts: vi.fn() }));

vi.mock("../domesticApi", async (importOriginal) => ({ ...(await importOriginal<typeof import("../domesticApi")>()), getEdicts, saveEdicts }));

function serverEdicts(): Edicts {
  return {
    forceRation: "Full",
    populations: [
      { assetId: 900, assetName: "Civilians", nationalityPlayerId: 1, nationalityName: "Testers", isCivilians: true, ration: "Full" },
      { assetId: 901, assetName: "Slaves", nationalityPlayerId: 2, nationalityName: "Others", isCivilians: false, ration: "Half" },
    ],
  };
}

async function renderDialog() {
  render(<DomesticAdvisorDialog show onClose={() => {}} />);
  await screen.findByLabelText("Ration, Forces");
}

/** Moves a ration slider to a step, counted from Quarter at 0. */
function slideTo(label: string, step: number) {
  fireEvent.change(screen.getByLabelText(label), { target: { value: String(step) } });
}

beforeEach(() => {
  getEdicts.mockReset().mockResolvedValue(serverEdicts());
  saveEdicts.mockReset().mockResolvedValue(undefined);
});

describe("EdictsPage", () => {
  it("lists the Forces, the Civilians and each subjugated group with its current ration, so the player sees every group they feed", async () => {
    await renderDialog();

    expect(screen.getByLabelText("Ration, Forces")).toHaveAttribute("aria-valuetext", "×1");
    expect(screen.getByLabelText("Ration, Civilians")).toHaveAttribute("aria-valuetext", "×1");
    expect(screen.getByLabelText("Ration, Slaves — Others")).toHaveAttribute("aria-valuetext", "×0.5");
  });

  it("slides across every ration step from the smallest to the generous one", async () => {
    await renderDialog();

    const slider = screen.getByLabelText("Ration, Forces");

    expect(slider).toHaveAttribute("min", "0");
    expect(slider).toHaveAttribute("max", "4");

    slideTo("Ration, Forces", 0);
    expect(slider).toHaveAttribute("aria-valuetext", "×0.25");

    slideTo("Ration, Forces", 4);
    expect(slider).toHaveAttribute("aria-valuetext", "×1.25");
  });

  it("explains what a ration is behind the hint icon on Rations rather than in a paragraph", async () => {
    await renderDialog();

    expect(screen.getByRole("img", { name: /share of its food requirement/ })).toBeInTheDocument();
  });

  it("saves from the dialog footer, sending the whole set of rations since a save writes every group the page shows", async () => {
    await renderDialog();

    slideTo("Ration, Forces", 0);
    await userEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(saveEdicts).toHaveBeenCalledWith({
      forceRation: "Quarter",
      populations: [
        { assetId: 900, nationalityPlayerId: 1, ration: "Full" },
        { assetId: 901, nationalityPlayerId: 2, ration: "Half" },
      ],
    });
    expect(await screen.findByText("Saved.")).toBeInTheDocument();
  });

  it("sends nothing when Save is pressed on an unchanged page, so it is never resaved", async () => {
    await renderDialog();

    await userEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(saveEdicts).not.toHaveBeenCalled();
  });

  it("shows the server's reasons when a save is refused, so the player knows what to change", async () => {
    const response = { status: 400, data: { errors: ["Player 9 is not a player in this game."] } } as AxiosResponse;
    saveEdicts.mockRejectedValue(new AxiosError("Bad Request", "ERR_BAD_REQUEST", undefined, undefined, response));
    await renderDialog();

    slideTo("Ration, Slaves — Others", 0);
    await userEvent.click(screen.getByRole("button", { name: "Save" }));

    expect(await screen.findByText("Player 9 is not a player in this game.")).toBeInTheDocument();
  });
});
