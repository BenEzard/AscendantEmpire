// Looking at a tile's Battle Map from the Map Editor: getting there from the campaign map, and coming back to it as it was left.

import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { QueryClient, QueryClientProvider } from "@tanstack/react-query";

import { getBattleMapBiomes, getCampaignMapBiomes } from "@/api/biomesApi";
import { getCampaignMapGeographies } from "@/api/geographiesApi";
import { http } from "@/api/http";
import { getNewGameSettings } from "@/features/matchmaker/api/gameSettingsApi";
import type { Biome } from "@/types/map/Biome";
import type { Geography } from "@/types/map/Geography";
import { getBattleMapPreview } from "../../api/battleMapPreviewApi";
import { getGalleryMapResources } from "../../api/galleryMapResourcesApi";
import type { CampaignMapGalleryIndex } from "../../api/mapGalleryApi";
import { getMapResourceCatalogue } from "../../api/mapResourcesApi";
import { getCampaignMapStartPositions } from "../../api/startPositionsApi";
import type { OpenCampaignMapDialogProps } from "../OpenCampaignMapDialog";
import MapGalleryEditor from "../MapGalleryEditor";

vi.mock("@/api/biomesApi", () => ({ getCampaignMapBiomes: vi.fn(), getBattleMapBiomes: vi.fn() }));
vi.mock("@/api/geographiesApi", () => ({ getCampaignMapGeographies: vi.fn() }));
vi.mock("@/api/http", () => ({ http: { get: vi.fn() } }));
vi.mock("@/features/matchmaker/api/gameSettingsApi", () => ({ getNewGameSettings: vi.fn() }));
vi.mock("../../api/battleMapPreviewApi", () => ({ getBattleMapPreview: vi.fn() }));
vi.mock("../../api/galleryMapResourcesApi", () => ({ getGalleryMapResources: vi.fn() }));
vi.mock("../../api/mapResourcesApi", () => ({ getMapResourceCatalogue: vi.fn(), getAssets: vi.fn(async () => []) }));
vi.mock("../../api/startPositionsApi", () => ({ getCampaignMapStartPositions: vi.fn() }));

const MAP: CampaignMapGalleryIndex = {
  campaignMapGalleryIndexId: 7,
  mapName: "Test Map",
  description: "",
  width: 2,
  height: 1,
  horizontalWrap: false,
  verticalWrap: false,
};

// Stands in for the gallery browser, which is not what these tests are about.
vi.mock("../OpenCampaignMapDialog", () => ({
  default: ({ onOpenMap }: OpenCampaignMapDialogProps) => <button onClick={() => onOpenMap?.(MAP)}>Open test map</button>,
}));

const FIRST_TILE = "(0, 0); Grassland, Flat";
const SECOND_TILE = "(1, 0); Grassland, Flat";

const tool = (name: string) => screen.getByRole("radio", { name });
const seedInput = () => screen.getByRole<HTMLInputElement>("textbox", { name: "Seed" });

async function openEditor() {
  const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } });

  render(
    <QueryClientProvider client={queryClient}>
      <MapGalleryEditor />
    </QueryClientProvider>,
  );

  await userEvent.click(screen.getByRole("button", { name: "Open test map" }));
  await screen.findByTitle(FIRST_TILE);
  await userEvent.click(tool("View Battle Map"));
}

/** Opens a tile's Battle Map with the seed and size the dialog offers. */
async function viewBattleMap(tileTitle: string) {
  await userEvent.click(screen.getByTitle(tileTitle));
  await screen.findByRole("slider", { name: "Size" });
  await userEvent.click(screen.getByRole("button", { name: "View" }));
  await screen.findByRole("group", { name: "Terrain" });
}

beforeEach(() => {
  vi.clearAllMocks();
  vi.spyOn(window, "scrollTo").mockImplementation(() => {});

  const tile = { campaignMapGalleryIndexId: 7, yCoord: 0, biomeTypeId: "Grassland", campaignMapGeographyTypeId: "Flat", southRiver: "None", eastRiver: "None" };
  vi.mocked(http.get).mockResolvedValue({
    data: {
      campaignMapGalleryIndexId: 7,
      tiles: [
        { ...tile, xCoord: 0 },
        { ...tile, xCoord: 1 },
      ],
    },
  });

  vi.mocked(getCampaignMapBiomes).mockResolvedValue([{ biomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#90ee90" } as Biome]);
  vi.mocked(getBattleMapBiomes).mockResolvedValue([{ battleMapBiomeType: "Grassland", name: "Grassland", mapEditorHtmlColor: "#90ee90", mapEditorIcon: null }]);
  vi.mocked(getCampaignMapGeographies).mockResolvedValue([{ campaignMapGeographyType: "Flat", name: "Flat" } as Geography]);
  vi.mocked(getMapResourceCatalogue).mockResolvedValue([]);
  vi.mocked(getGalleryMapResources).mockResolvedValue([]);
  vi.mocked(getCampaignMapStartPositions).mockResolvedValue({ campaignMapGalleryIndexId: 7, startPositions: [] });
  vi.mocked(getNewGameSettings).mockResolvedValue({
    minimumPlayersPerGame: 2,
    maximumPlayersPerGame: 18,
    battleMapSettings: { minimumBattleMapSize: 18, maximumBattleMapSize: 51, defaultBattleMapSize: 36, battleMapSizeIncrement: 3 },
    technologySettings: { baseResearchPoints: 100, technologySpeedMultiplierPercent: 1000, technologyFuzzinessPercent: 0 },
  });
  vi.mocked(getBattleMapPreview).mockImplementation(async ({ seed }) => ({
    size: 1,
    seed,
    tiles: [{ x: 0, y: 0, altitudeLevel: 2, biomeTypeId: "Grassland", battleMapBiomeTypeId: "Grassland" }],
  }));
});

afterEach(() => {
  vi.restoreAllMocks();
});

describe("MapGalleryEditor's Battle Map tool", () => {
  it("asks which Battle Map to view, and does not inspect the tile", async () => {
    await openEditor();

    await userEvent.click(screen.getByTitle(SECOND_TILE));

    expect(screen.getByText("View Battle Map", { selector: "div" })).toBeInTheDocument();
    expect(screen.getByText(/Tile \(1, 0\): Grassland, Flat/)).toBeInTheDocument();
    expect(screen.queryByText("(1,0) Grassland, Flat")).not.toBeInTheDocument();
    expect(getBattleMapPreview).not.toHaveBeenCalled();
  });

  it("shows the Battle Map in place of the campaign map", async () => {
    await openEditor();

    await viewBattleMap(SECOND_TILE);

    expect(await screen.findByTitle("(0, 0); Grassland, height 2")).toBeVisible();
    expect(screen.getByTitle(FIRST_TILE)).not.toBeVisible();
    expect(screen.queryByRole("group", { name: "Editor Tools" })).not.toBeInTheDocument();
    expect(vi.mocked(getBattleMapPreview).mock.calls[0][0]).toMatchObject({ mapId: 7, x: 1, y: 0, size: 36 });
  });

  it("comes back to the campaign map with the tool still chosen and the page where it was", async () => {
    await openEditor();
    vi.spyOn(window, "scrollX", "get").mockReturnValue(30);
    vi.spyOn(window, "scrollY", "get").mockReturnValue(400);

    await viewBattleMap(FIRST_TILE);
    await userEvent.click(screen.getByRole("button", { name: "Campaign Map" }));

    expect(screen.getByTitle(FIRST_TILE)).toBeVisible();
    expect(tool("View Battle Map")).toBeChecked();
    expect(screen.queryByRole("group", { name: "Terrain" })).not.toBeInTheDocument();
    expect(window.scrollTo).toHaveBeenLastCalledWith(30, 400);
  });

  it("offers the last seed used on the next tile", async () => {
    await openEditor();
    await viewBattleMap(FIRST_TILE);

    await userEvent.click(within(screen.getByRole("group", { name: "Terrain" })).getByRole("button", { name: "Random" }));
    await waitFor(() => expect(getBattleMapPreview).toHaveBeenCalledTimes(2));
    const lastSeed = seedInput().value;

    await userEvent.click(screen.getByRole("button", { name: "Campaign Map" }));
    await userEvent.click(screen.getByTitle(SECOND_TILE));

    expect(seedInput().value).toBe(lastSeed);
  });
});
