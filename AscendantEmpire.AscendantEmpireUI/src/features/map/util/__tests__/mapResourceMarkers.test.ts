import type { PlayerMapResource, PlayerMapResourceAssetAmount } from "@/features/map/api/playerMapResourceApi";
import type { TileMapResourceAssetAmount, TileMapResourceMarker } from "@/features/map/components/TileTypes";
import { describeMapResource, describeMapResources, drawableAssetAmounts, groupMapResourcesByTile } from "../mapResourceMarkers";

const resource = (overrides: Partial<PlayerMapResource> = {}): PlayerMapResource => ({
  x: 3,
  y: 4,
  slot: 1,
  mapResourceTypeId: 7,
  code: "BERRY",
  displayName: "Berries",
  iconPath: "/resources/food/berries_40px.png",
  requiredTechnologyName: null,
  isObserved: true,
  estimatedQuantity: 1250,
  assetAmounts: [],
  ...overrides,
});

const wireAssetAmount = (overrides: Partial<PlayerMapResourceAssetAmount> = {}): PlayerMapResourceAssetAmount => ({
  assetId: 1,
  displayName: "Oak",
  iconPath: "/assets/wood/oak_40px.png",
  estimatedAmount: 200,
  ...overrides,
});

const assetAmount = (overrides: Partial<TileMapResourceAssetAmount> = {}): TileMapResourceAssetAmount => ({
  assetId: 1,
  name: "Oak",
  iconPath: "/assets/wood/oak_40px.png",
  estimatedAmount: 200,
  ...overrides,
});

/** A distribution, which carries no icon of its own and no single quantity — only its per-asset amounts. */
const timber = (assetAmounts: readonly TileMapResourceAssetAmount[]): TileMapResourceMarker => ({
  slot: 1,
  name: "Timber",
  iconPath: null,
  requiredTechnologyName: null,
  estimatedQuantity: null,
  assetAmounts,
});

describe("groupMapResourcesByTile", () => {
  it("keys each tile the way the rest of the grid does", () => {
    const byTile = groupMapResourcesByTile([resource(), resource({ x: 9, y: 0 })]);

    expect([...byTile.keys()]).toEqual(["3,4", "9,0"]);
  });

  /** Two resources on one tile are drawn in slot order, so neither shifts position between reads. */
  it("orders a tile's resources by slot", () => {
    const byTile = groupMapResourcesByTile([resource({ slot: 2, displayName: "Copper" }), resource({ slot: 1 })]);

    expect(byTile.get("3,4")!.map((marker) => marker.name)).toEqual(["Berries", "Copper"]);
  });

  /** The tile decides what to draw: a resource with no icon still has to reach it, for the hover title. */
  it("keeps a resource whose type has no icon", () => {
    const byTile = groupMapResourcesByTile([resource({ displayName: "Wood", iconPath: null })]);

    expect(byTile.get("3,4")).toEqual([{ slot: 1, name: "Wood", iconPath: null, requiredTechnologyName: null, estimatedQuantity: 1250, assetAmounts: [] }]);
  });

  it("gives no entry for a tile with nothing on it", () => {
    expect(groupMapResourcesByTile([resource()]).get("0,0")).toBeUndefined();
  });

  /** The wire says displayName and the marker says name, matching the type's own field beside it. This is where that mapping happens. */
  it("carries a distribution's asset amounts onto the marker", () => {
    const byTile = groupMapResourcesByTile([resource({ assetAmounts: [wireAssetAmount({ displayName: "Cedar", estimatedAmount: 50 })] })]);

    expect(byTile.get("3,4")![0].assetAmounts).toEqual([{ assetId: 1, name: "Cedar", iconPath: "/assets/wood/oak_40px.png", estimatedAmount: 50 }]);
  });

  /** Nothing is filtered here: the marker is the whole of what the tile knows, and each consumer decides what to draw. */
  it("keeps a trace amount on the marker for its consumers to judge", () => {
    const byTile = groupMapResourcesByTile([resource({ assetAmounts: [wireAssetAmount({ estimatedAmount: 0.4 })] })]);

    expect(byTile.get("3,4")![0].assetAmounts).toHaveLength(1);
  });
});

describe("describeMapResources", () => {
  /** Each figure is tilded: a quantity shown for a patch is always the player's fuzzed estimate of it, never the true amount. */
  it("names each resource with its estimate", () => {
    const markers = groupMapResourcesByTile([resource(), resource({ slot: 2, displayName: "Copper", estimatedQuantity: 340 })]).get("3,4")!;

    expect(describeMapResources(markers)).toBe("Berries (~1.2k), Copper (~340)");
  });

  /** A patch the player cannot see the size of is not a patch that has been stripped bare, so it is named without a number rather than with a 0. */
  it("names a resource with no estimate without a number", () => {
    const markers = groupMapResourcesByTile([resource({ estimatedQuantity: null })]).get("3,4")!;

    expect(describeMapResources(markers)).toBe("Berries");
  });
});

describe("drawableAssetAmounts", () => {
  /** A wood the player could do something with. */
  it("keeps an asset whose estimate reads as a figure", () => {
    expect(drawableAssetAmounts(timber([assetAmount({ estimatedAmount: 200 })])).map((amount) => amount.name)).toEqual(["Oak"]);
  });

  /** A trace cannot be extracted and its share never grows, so it is a wood the player can never use. */
  it("drops an asset the formatter would render as zero", () => {
    expect(drawableAssetAmounts(timber([assetAmount({ estimatedAmount: 0.4 })]))).toEqual([]);
  });

  /** The boundary is the formatter's floor, not a threshold of this helper's own. */
  it("keeps an asset at exactly the formatter's floor", () => {
    expect(drawableAssetAmounts(timber([assetAmount({ estimatedAmount: 1 })]))).toHaveLength(1);
  });

  it("gives nothing for a marker that carries no assets", () => {
    expect(drawableAssetAmounts(timber([]))).toEqual([]);
  });
});

describe("describeMapResource", () => {
  /** The woods, not the type alone: which woods are in a forest is the useful fact about it. */
  it("names a distribution's assets with their estimates", () => {
    const marker = timber([assetAmount({ name: "Oak", estimatedAmount: 200 }), assetAmount({ assetId: 2, name: "Generic", estimatedAmount: 10000 })]);

    expect(describeMapResource(marker)).toBe("Timber: Oak (~200), Generic (~10k)");
  });

  /** A trace is absent from the title for the same reason it is absent from the bar. */
  it("leaves a trace out of the description", () => {
    const marker = timber([assetAmount({ name: "Oak", estimatedAmount: 200 }), assetAmount({ assetId: 2, name: "Ebony", estimatedAmount: 0.4 })]);

    expect(describeMapResource(marker)).toBe("Timber: Oak (~200)");
  });

  /** Off live sight a distribution carries no amounts, and it is still named: the player found it, and it has not stopped existing. */
  it("names a distribution alone when it carries no drawable assets", () => {
    expect(describeMapResource(timber([assetAmount({ estimatedAmount: 0.4 })]))).toBe("Timber");
  });

  /** The player can see it but not use it, so the tooltip says why. Read off the wire's shape, so the name is known to reach the marker. */
  it("names the technology a resource is waiting for", () => {
    const [marker] = groupMapResourcesByTile([resource({ displayName: "Deer", estimatedQuantity: 40, requiredTechnologyName: "Tracking" })]).get("3,4")!;

    expect(describeMapResource(marker)).toBe("Deer (~40) – needs Tracking");
  });
});
