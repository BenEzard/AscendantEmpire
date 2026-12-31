import { getPlayerMapResources } from "../playerMapResourceApi";
import { http } from "@/api/http";

vi.mock("@/api/http", () => ({ http: { get: vi.fn() } }));

const get = vi.mocked(http.get);

describe("getPlayerMapResources", () => {
  it("reads the whole map's resources from the player endpoint", async () => {
    get.mockResolvedValue({ data: { resources: [] } });

    await getPlayerMapResources();

    expect(get).toHaveBeenCalledWith("/campaign-map/player/map-resources");
  });

  /** The entry carries its type's id; what that type is called and what to draw for it comes from the lookup beside it. */
  it("reads an entry's fields off the wire, resolving its type through the lookup", async () => {
    get.mockResolvedValue({
      data: {
        resources: [{ x: 3, y: 4, slot: 2, mapResourceTypeId: 7, isObserved: true, estimatedQuantity: 1250.5 }],
        types: [{ id: 7, code: "BERRY", displayName: "Berries", iconPath: "/resources/food/berries_40px.png", requiredTechnologyName: "Foraging" }],
      },
    });

    await expect(getPlayerMapResources()).resolves.toEqual([
      {
        x: 3,
        y: 4,
        slot: 2,
        mapResourceTypeId: 7,
        code: "BERRY",
        displayName: "Berries",
        iconPath: "/resources/food/berries_40px.png",
        requiredTechnologyName: "Foraging",
        isObserved: true,
        estimatedQuantity: 1250.5,
        assetAmounts: [],
      },
    ]);
  });

  /** One description serves every tile that holds the type, which is the whole point of the lookup. */
  it("resolves every entry of one type through the same description", async () => {
    get.mockResolvedValue({
      data: {
        resources: [
          { x: 1, y: 1, slot: 1, mapResourceTypeId: 7 },
          { x: 2, y: 2, slot: 1, mapResourceTypeId: 7 },
        ],
        types: [{ id: 7, code: "BERRY", displayName: "Berries", iconPath: "/resources/food/berries_40px.png" }],
      },
    });

    const resources = await getPlayerMapResources();

    expect(resources.map((resource) => resource.displayName)).toEqual(["Berries", "Berries"]);
  });

  /** A type the lookup does not describe leaves the entry drawable as the unnamed patch it already was, rather than losing the tile. */
  it("reads an entry whose type is absent from the lookup as unnamed", async () => {
    get.mockResolvedValue({ data: { resources: [{ x: 1, y: 1, slot: 1, mapResourceTypeId: 7 }], types: [] } });

    const resources = await getPlayerMapResources();

    expect(resources[0]).toMatchObject({ code: "", displayName: "", iconPath: null });
  });

  /** A distribution's woods, each with the player's own estimate of it, named through the asset lookup. */
  it("reads a distribution's asset amounts off the wire, resolving each asset through the lookup", async () => {
    get.mockResolvedValue({
      data: {
        resources: [{ x: 3, y: 4, slot: 1, assetAmounts: [{ assetId: 11, estimatedAmount: 200.25 }] }],
        assets: [{ id: 11, displayName: "Oak", iconPath: "/assets/wood/oak_40px.png" }],
      },
    });

    const resources = await getPlayerMapResources();

    expect(resources[0].assetAmounts).toEqual([{ assetId: 11, displayName: "Oak", iconPath: "/assets/wood/oak_40px.png", estimatedAmount: 200.25 }]);
  });

  /** An asset the lookup does not describe keeps its figure and falls back to the generic glyph, as an asset with an empty path does. */
  it("reads an amount whose asset is absent from the lookup as unnamed", async () => {
    get.mockResolvedValue({ data: { resources: [{ x: 1, y: 1, slot: 1, assetAmounts: [{ assetId: 11, estimatedAmount: 200 }] }], assets: [] } });

    const resources = await getPlayerMapResources();

    expect(resources[0].assetAmounts).toEqual([{ assetId: 11, displayName: "", iconPath: "", estimatedAmount: 200 }]);
  });

  /** An amount missing its id or its figure is dropped, not defaulted: a wood listed as "0" would claim it has been stripped out of the tile. */
  it("drops an asset amount that arrives without an id or a figure", async () => {
    get.mockResolvedValue({
      data: {
        resources: [{ x: 3, y: 4, slot: 1, assetAmounts: [{ estimatedAmount: 200 }, { assetId: 12 }, { assetId: 13, estimatedAmount: 50 }] }],
      },
    });

    const resources = await getPlayerMapResources();

    expect(resources[0].assetAmounts.map((amount) => amount.assetId)).toEqual([13]);
  });

  /** An entry with no amounts at all is every kind but a watched distribution, so the array has to be there and empty rather than undefined. */
  it("reads missing asset amounts as none", async () => {
    get.mockResolvedValue({ data: { resources: [{ x: 1, y: 1, slot: 1, isObserved: false }] } });

    const resources = await getPlayerMapResources();

    expect(resources[0].assetAmounts).toEqual([]);
  });

  /** An unwatched tile's resource arrives with no quantity, which has to stay null: a 0 in its place would read as a patch stripped bare. */
  it("keeps a missing quantity as null", async () => {
    get.mockResolvedValue({ data: { resources: [{ x: 1, y: 1, slot: 1, isObserved: false }] } });

    const resources = await getPlayerMapResources();

    expect(resources[0].estimatedQuantity).toBeNull();
    expect(resources[0].iconPath).toBeNull();
  });

  it("reads a response with no resources as none", async () => {
    get.mockResolvedValue({ data: {} });

    await expect(getPlayerMapResources()).resolves.toEqual([]);
  });
});
