// The Battle Map screen: when it asks the server for a map, which answer it shows, and what stays on screen when a request fails.

import { act, fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";

import { getBattleMapBiomes } from "@/api/biomesApi";
import { getNewGameSettings } from "@/features/matchmaker/api/gameSettingsApi";
import { getBattleMapPreview, getBattleMapPreviewVision, type BattleMapPreview, type BattleMapPreviewParams } from "../../../api/battleMapPreviewApi";
import BattleMapView from "../BattleMapView";

vi.mock("@/api/biomesApi", () => ({ getBattleMapBiomes: vi.fn() }));
vi.mock("@/features/matchmaker/api/gameSettingsApi", () => ({ getNewGameSettings: vi.fn() }));
vi.mock("../../../api/battleMapPreviewApi", () => ({ getBattleMapPreview: vi.fn(), getBattleMapPreviewVision: vi.fn() }));

/** A tiny map whose first tile has the given height, so one answer can be told from another. */
function mapOf(params: BattleMapPreviewParams, altitudeLevel: number): BattleMapPreview {
  return {
    size: 2,
    seed: params.seed,
    tiles: [
      { x: 0, y: 0, altitudeLevel, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland" },
      { x: 1, y: 0, altitudeLevel: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland" },
      { x: 0, y: 1, altitudeLevel: 0, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland" },
      { x: 1, y: 1, altitudeLevel: -1, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Shallows" },
    ],
  };
}

const firstTile = (altitudeLevel: number) => `(0, 0); Grassland, height ${altitudeLevel}`;

const preview = vi.mocked(getBattleMapPreview);
const vision = vi.mocked(getBattleMapPreviewVision);

async function renderView() {
  const onClose = vi.fn();
  const onChoiceChange = vi.fn();
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  render(
    <QueryClientProvider client={queryClient}>
      <BattleMapView
        mapId={7}
        tile={{ x: 3, y: 4, description: "Grassland, Flat" }}
        initial={{ seed: "11", size: 36 }}
        onChoiceChange={onChoiceChange}
        onClose={onClose}
      />
    </QueryClientProvider>,
  );

  await screen.findByRole("slider", { name: "Size" });

  return { onClose, onChoiceChange };
}

const seedInput = () => screen.getByRole<HTMLInputElement>("textbox", { name: "Seed" });
const click = (name: string) => userEvent.click(screen.getByRole("button", { name }));

beforeEach(() => {
  vi.clearAllMocks();
  preview.mockReset();
  preview.mockImplementation(async (params) => mapOf(params, 1));
  vision.mockResolvedValue({ seenTiles: [{ x: 0, y: 0 }] });
  vi.mocked(getBattleMapBiomes).mockResolvedValue([
    { battleMapBiomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#90ee90", mapEditorIcon: null },
    { battleMapBiomeType: "Shallows", name: "Shallows", mapEditorHtmlColor: "#4fb3f0", mapEditorIcon: "Ripple" },
  ]);
  vi.mocked(getNewGameSettings).mockResolvedValue({
    minimumPlayersPerGame: 2,
    maximumPlayersPerGame: 18,
    battleMapSettings: { minimumBattleMapSize: 18, maximumBattleMapSize: 51, defaultBattleMapSize: 51, battleMapSizeIncrement: 3 },
    technologySettings: { baseResearchPoints: 100, technologySpeedMultiplierPercent: 1000, technologyFuzzinessPercent: 0 },
  });
});

describe("BattleMapView", () => {
  it("opens on the seed and size it is given", async () => {
    await renderView();

    expect(await screen.findByTitle(firstTile(1))).toBeInTheDocument();
    expect(screen.getByTitle("(1, 1); Shallows, height -1")).toBeInTheDocument();
    expect(preview).toHaveBeenCalledTimes(1);
    expect(preview.mock.calls[0][0]).toEqual({ mapId: 7, x: 3, y: 4, seed: "11", size: 36 });
  });

  it("waits for Generate before asking for a typed seed", async () => {
    const { onChoiceChange } = await renderView();

    fireEvent.change(seedInput(), { target: { value: "9007199254740993" } });
    expect(preview).toHaveBeenCalledTimes(1);

    await click("Generate");

    await waitFor(() => expect(preview).toHaveBeenCalledTimes(2));
    expect(preview.mock.calls[1][0].seed).toBe("9007199254740993");
    expect(onChoiceChange).toHaveBeenLastCalledWith({ seed: "9007199254740993", size: 36 });
  });

  it("refuses an invalid seed", async () => {
    await renderView();

    fireEvent.change(seedInput(), { target: { value: "abc" } });
    await click("Generate");

    expect(screen.getByText("Seed must be a whole number.")).toBeInTheDocument();
    expect(preview).toHaveBeenCalledTimes(1);
  });

  it("generates at once on Random, with the seed it shows", async () => {
    await renderView();

    await click("Random");

    await waitFor(() => expect(preview).toHaveBeenCalledTimes(2));
    expect(preview.mock.calls[1][0].seed).toBe(seedInput().value);
    expect(seedInput().value).not.toBe("11");
  });

  it("shows only the latest answer, even when an earlier one arrives after it", async () => {
    await renderView();
    await screen.findByTitle(firstTile(1));

    const answers: ((map: BattleMapPreview) => void)[] = [];
    preview.mockImplementation(() => new Promise((resolve) => answers.push(resolve)));

    await click("Random");
    await click("Random");
    await waitFor(() => expect(answers).toHaveLength(2));

    await act(async () => answers[1](mapOf(preview.mock.calls[2][0], 3)));
    await act(async () => answers[0](mapOf(preview.mock.calls[1][0], 2)));

    expect(await screen.findByTitle(firstTile(3))).toBeInTheDocument();
    expect(screen.queryByTitle(firstTile(2))).not.toBeInTheDocument();
  });

  it("keeps the last map when a request fails, and tries the same seed again on Generate", async () => {
    await renderView();
    await screen.findByTitle(firstTile(1));

    preview.mockRejectedValueOnce(new Error("Server stopped"));
    await click("Random");

    expect(await screen.findByRole("alert")).toHaveTextContent("Server stopped");
    expect(screen.getByTitle(firstTile(1))).toBeInTheDocument();

    preview.mockImplementation(async (params) => mapOf(params, 4));
    await click("Generate");

    expect(await screen.findByTitle(firstTile(4))).toBeInTheDocument();
    expect(screen.queryByRole("alert")).not.toBeInTheDocument();
  });

  it("shows height numbers only when they are switched on", async () => {
    await renderView();
    await screen.findByTitle(firstTile(1));

    expect(screen.queryByText("-1")).not.toBeInTheDocument();

    await click("Height numbers");

    expect(screen.getByText("-1")).toBeInTheDocument();
  });

  it("hides the legend until it is switched on, then names the biomes on the map", async () => {
    await renderView();
    await screen.findByTitle(firstTile(1));

    expect(screen.queryByRole("complementary", { name: "Battle map legend" })).not.toBeInTheDocument();

    await click("Legend");

    const legend = screen.getByRole("list", { name: "Biomes on this map" });
    expect(legend).toHaveTextContent("Grassland");
    expect(legend).toHaveTextContent("Shallows");
  });

  it("describes the tile last clicked", async () => {
    await renderView();
    await screen.findByTitle(firstTile(1));

    expect(screen.queryByLabelText("Tile toolbar")).not.toBeInTheDocument();

    await userEvent.click(screen.getByTitle("(1, 1); Shallows, height -1"));

    expect(screen.getByLabelText("Tile toolbar")).toHaveTextContent("Shallows, height -1(1, 1)");
    expect(screen.getByTestId("tile-circle")).toBeInTheDocument();
  });

  it("outlines and dots what can be seen from the clicked tile, only while line of sight is switched on", async () => {
    await renderView();
    await userEvent.click(await screen.findByTitle(firstTile(1)));

    expect(vision).not.toHaveBeenCalled();

    await click("Line of sight");

    expect(await screen.findByTestId("tile-outline")).toBeInTheDocument();
    expect(screen.getByTestId("tile-dots")).toBeInTheDocument();
    expect(vision.mock.calls[0][0]).toEqual({ mapId: 7, x: 3, y: 4, seed: "11", size: 2, battleX: 0, battleY: 0, sight: 1 });

    await userEvent.click(screen.getByTitle("(1, 1); Shallows, height -1"));

    await waitFor(() => expect(vision.mock.lastCall?.[0]).toMatchObject({ battleX: 1, battleY: 1 }));

    await click("Line of sight");

    expect(screen.queryByTestId("tile-outline")).not.toBeInTheDocument();
    expect(screen.queryByTestId("tile-dots")).not.toBeInTheDocument();
  });

  it("asks again with a new Sight, but not with one the server would refuse", async () => {
    await renderView();
    await userEvent.click(await screen.findByTitle(firstTile(1)));
    await click("Line of sight");
    await screen.findByTestId("tile-outline");

    fireEvent.change(screen.getByRole("spinbutton", { name: "Sight" }), { target: { value: "2.5" } });

    await waitFor(() => expect(vision.mock.lastCall?.[0].sight).toBe(2.5));

    fireEvent.change(screen.getByRole("spinbutton", { name: "Sight" }), { target: { value: "1001" } });

    expect(screen.queryByTestId("tile-outline")).not.toBeInTheDocument();
    expect(vision).toHaveBeenCalledTimes(2);
  });

  it("goes back to the campaign map", async () => {
    const { onClose } = await renderView();

    await click("Campaign Map");

    expect(onClose).toHaveBeenCalledTimes(1);
  });
});
