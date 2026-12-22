// The dialog that asks which Battle Map to look at: its defaults, its seed rules, and that it waits for the server's size limits.

import { fireEvent, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";

import { getNewGameSettings, type NewGameSettings } from "@/features/matchmaker/api/gameSettingsApi";
import { seedError } from "../../../tools/battleMapSeed";
import type { BattleMapChoice } from "../../../types/BattleMapTypes";
import ViewBattleMapDialog from "../ViewBattleMapDialog";

vi.mock("@/features/matchmaker/api/gameSettingsApi", () => ({ getNewGameSettings: vi.fn() }));

const SETTINGS: NewGameSettings = {
  minimumPlayersPerGame: 2,
  maximumPlayersPerGame: 18,
  battleMapSettings: { minimumBattleMapSize: 18, maximumBattleMapSize: 51, defaultBattleMapSize: 36, battleMapSizeIncrement: 3 },
  technologySettings: { baseResearchPoints: 100, technologySpeedMultiplierPercent: 1000, technologyFuzzinessPercent: 0 },
};

const TILE = { x: 3, y: 4, description: "Grassland, Flat" };

function renderDialog(initial: BattleMapChoice | null = null) {
  const onView = vi.fn();
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  render(
    <QueryClientProvider client={queryClient}>
      <ViewBattleMapDialog tile={TILE} initial={initial} onCancel={vi.fn()} onView={onView} />
    </QueryClientProvider>,
  );

  return { onView };
}

const seedInput = () => screen.getByRole<HTMLInputElement>("textbox", { name: "Seed" });
const sizeSlider = () => screen.findByRole<HTMLInputElement>("slider", { name: "Size" });
const viewButton = () => screen.getByRole("button", { name: "View" });

beforeEach(() => {
  vi.clearAllMocks();
  vi.mocked(getNewGameSettings).mockResolvedValue(SETTINGS);
});

describe("ViewBattleMapDialog", () => {
  it("names the tile, and opens on the default size with a usable seed", async () => {
    renderDialog();

    expect((await sizeSlider()).value).toBe("36");
    expect(seedError(seedInput().value)).toBeNull();
    expect(screen.getByText(/\(3, 4\)/)).toBeInTheDocument();
  });

  it("offers the seed and size it is given", async () => {
    renderDialog({ seed: "77", size: 21 });

    expect((await sizeSlider()).value).toBe("21");
    expect(seedInput().value).toBe("77");
  });

  it("explains an invalid seed and does not view it", async () => {
    const { onView } = renderDialog();
    await sizeSlider();

    fireEvent.change(seedInput(), { target: { value: "1.5" } });
    await userEvent.click(viewButton());

    expect(screen.getByText("Seed must be a whole number.")).toBeInTheDocument();
    expect(onView).not.toHaveBeenCalled();
  });

  it("passes on a seed too long for a JavaScript number exactly as typed", async () => {
    const { onView } = renderDialog();
    await sizeSlider();

    fireEvent.change(seedInput(), { target: { value: "9007199254740993" } });
    await userEvent.click(viewButton());

    expect(onView).toHaveBeenCalledWith({ seed: "9007199254740993", size: 36 });
  });

  it("chooses another seed on Random", async () => {
    renderDialog({ seed: "-1", size: 21 });
    await sizeSlider();

    await userEvent.click(screen.getByRole("button", { name: "Random" }));

    expect(seedInput().value).not.toBe("-1");
    expect(seedError(seedInput().value)).toBeNull();
  });

  it("cannot view until the size limits arrive", async () => {
    vi.mocked(getNewGameSettings).mockReturnValue(new Promise(() => {}));
    renderDialog();

    expect(viewButton()).toBeDisabled();
  });

  it("says so when the size limits cannot be loaded", async () => {
    vi.mocked(getNewGameSettings).mockRejectedValue(new Error("Server unavailable"));
    renderDialog();

    expect(await screen.findByRole("alert")).toHaveTextContent("Server unavailable");
    expect(viewButton()).toBeDisabled();
  });
});
