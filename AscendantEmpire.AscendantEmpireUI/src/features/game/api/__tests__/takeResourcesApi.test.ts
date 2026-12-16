import { getTakeResourcesOptions, takeResources } from "../takeResourcesApi";
import { http } from "@/api/http";

vi.mock("@/api/http", () => ({ http: { get: vi.fn(), post: vi.fn() } }));

const get = vi.mocked(http.get);
const post = vi.mocked(http.post);

const EMPTY_OPTIONS = { data: { tileAssets: [], forces: [] } };

describe("getTakeResourcesOptions", () => {
  /**
   * The repeated `id=` form is the whole reason the query is built by hand: axios's own array serialisation emits
   * `id[]=`, which the endpoint's [FromQuery(Name = "id")] will not bind, so the call would silently ask about no forces.
   */
  it("sends each force as its own id parameter", async () => {
    get.mockResolvedValue(EMPTY_OPTIONS);

    await getTakeResourcesOptions([4, 9]);

    expect(get).toHaveBeenCalledWith("/force-orders/actions/take-resources/options?id=4&id=9");
  });

  it("asks about a single force without an array suffix", async () => {
    get.mockResolvedValue(EMPTY_OPTIONS);

    await getTakeResourcesOptions([7]);

    expect(get).toHaveBeenCalledWith("/force-orders/actions/take-resources/options?id=7");
  });

  /** The weight and the estimate flag are what the dialog prices every drag with, so they have to survive the wire intact. */
  it("reads a tile asset's fields off the wire", async () => {
    get.mockResolvedValue({
      data: {
        tileAssets: [
          { assetId: 7, assetDisplayName: "Berries", iconPath: "/assets/berries.png", quantity: 240, carryingWeight: 1, isEstimate: true },
        ],
        forces: [],
      },
    });

    const options = await getTakeResourcesOptions([5]);

    expect(options.tileAssets[0]).toEqual({
      assetId: 7,
      assetDisplayName: "Berries",
      iconPath: "/assets/berries.png",
      quantity: 240,
      carryingWeight: 1,
      isEstimate: true,
    });
  });

  it("reads a force's capacity, turn and current hold off the wire", async () => {
    get.mockResolvedValue({
      data: {
        tileAssets: [],
        forces: [
          {
            unitInstanceId: 4,
            displayName: "Settler",
            unitTemplateId: 2,
            healthyCount: 90,
            injuredCount: 10,
            initialStrength: 100,
            campaignMovementRemaining: 1,
            campaignMovementPoints: 1,
            turnRemaining: 1,
            carryingCapacity: 270,
            carrying: [{ assetId: 7, assetDisplayName: "Berries", iconPath: "/assets/berries.png", quantity: 20, carryingWeight: 1 }],
          },
        ],
      },
    });

    const options = await getTakeResourcesOptions([4]);

    expect(options.forces[0].carryingCapacity).toBe(270);
    expect(options.forces[0].turnRemaining).toBe(1);
    expect(options.forces[0].carrying).toHaveLength(1);
  });
});

describe("takeResources", () => {
  /** The game and player come from the game token, and the tile and the patches are the server's business, so the body is the plan alone. */
  it("posts the plan as each force's intended hold", async () => {
    post.mockResolvedValue({ data: { xCoord: 1, yCoord: 1, forces: [], resources: [], dropped: [], banked: [], returned: [] } });

    const request = {
      forces: [
        { unitInstanceId: 4, carrying: [{ assetId: 7, quantity: 30 }] },
        { unitInstanceId: 9, carrying: [] },
      ],
    };

    await takeResources(request);

    expect(post).toHaveBeenCalledWith("/force-orders/take-resources", request);
  });

  it("returns what each force came away with, what it cost the tile, and where what was dropped went", async () => {
    post.mockResolvedValue({
      data: {
        xCoord: 3,
        yCoord: 4,
        forces: [
          {
            unitInstanceId: 4,
            displayName: "Settler",
            spentTurn: true,
            gained: [{ assetId: 7, assetDisplayName: "Berries", amount: 30 }],
            gaveAway: [],
            shortfall: [{ assetId: 7, assetDisplayName: "Berries", amount: 5 }],
          },
          { unitInstanceId: 9, displayName: "Scout", spentTurn: false, gained: [], gaveAway: [], shortfall: [] },
        ],
        resources: [{ mapResourceInstanceId: 41, displayName: "Berry Patch", unitsTaken: 35, isExhausted: true }],
        dropped: [{ assetId: 8, assetDisplayName: "Rocks", amount: 2 }],
        banked: [{ assetId: 9, assetDisplayName: "Wood", amount: 4 }],
        returned: [],
      },
    });

    const result = await takeResources({ forces: [{ unitInstanceId: 4, carrying: [{ assetId: 7, quantity: 35 }] }] });

    expect(result.forces[0].shortfall[0].amount).toBe(5);
    expect(result.resources[0].isExhausted).toBe(true);
    expect(result.dropped[0].assetDisplayName).toBe("Rocks");
    expect(result.banked[0].amount).toBe(4);
  });
});
