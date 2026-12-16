import { getPlayerTileAssets } from "../playerTileAssetApi";
import { http } from "@/api/http";

vi.mock("@/api/http", () => ({ http: { get: vi.fn() } }));

const get = vi.mocked(http.get);

describe("getPlayerTileAssets", () => {
  it("reads the whole map's piles from the player endpoint", async () => {
    get.mockResolvedValue({ data: { piles: [] } });

    await getPlayerTileAssets();

    expect(get).toHaveBeenCalledWith("/campaign-map/player/tile-assets");
  });

  /** A pile carries its asset's id; what the asset is called and what to draw for it comes from the lookup beside it. */
  it("resolves names and icons from the lookup", async () => {
    get.mockResolvedValue({
      data: {
        piles: [{ x: 3, y: 4, assetId: 7, quantity: 20, isObserved: false }],
        assets: [{ id: 7, displayName: "Wood", iconPath: "/assets/wood.png" }],
      },
    });

    await expect(getPlayerTileAssets()).resolves.toEqual([
      { x: 3, y: 4, assetId: 7, displayName: "Wood", iconPath: "/assets/wood.png", quantity: 20, isObserved: false },
    ]);
  });
});
