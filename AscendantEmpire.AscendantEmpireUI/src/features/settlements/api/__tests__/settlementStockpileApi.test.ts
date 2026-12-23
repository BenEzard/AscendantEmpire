import { http } from "@/api/http";

import { getSettlementStockpile, type SettlementHolding } from "../settlementStockpileApi";

vi.mock("@/api/http", () => ({ http: { get: vi.fn() } }));

const get = vi.mocked(http.get);

function holding(overrides: Partial<SettlementHolding> = {}): SettlementHolding {
  return {
    assetId: 1,
    assetCode: "ConstructionMaterials.Wood.Logs.OakLog",
    displayName: "Oak Log",
    iconPath: "/resources/oak.png",
    assetGrade: "None",
    assetGroupId: 10,
    quantity: 4,
    ...overrides,
  };
}

function bank(assetBankId: number, holdings: SettlementHolding[]) {
  return { assetBankId, settlementId: assetBankId * 10, networkKey: "key", holdings };
}

describe("getSettlementStockpile", () => {
  beforeEach(() => {
    get.mockReset();
  });

  /** The endpoint returns the whole road network, but the page shows only what this settlement's own bank holds. */
  it("keeps only the site's own bank out of the network", async () => {
    const own = holding({ assetId: 1, displayName: "Oak Log" });
    get.mockResolvedValue({
      data: { networkKey: "key", siteAssetBankId: 2, banks: [bank(1, [holding({ assetId: 9, displayName: "Elsewhere" })]), bank(2, [own])] },
    });

    await expect(getSettlementStockpile(5)).resolves.toEqual([own]);
    expect(get).toHaveBeenCalledWith("/player/asset-banks/5");
  });

  /** The page lists only what the settlement holds, so a balance rounded down to nothing is left out. */
  it("leaves out holdings with a quantity of zero", async () => {
    const held = holding({ assetId: 1, quantity: 3 });
    get.mockResolvedValue({ data: { networkKey: "key", siteAssetBankId: 1, banks: [bank(1, [held, holding({ assetId: 2, quantity: 0 })])] } });

    await expect(getSettlementStockpile(5)).resolves.toEqual([held]);
  });

  /** A response without the site's bank shows as nothing held rather than breaking the page. */
  it("returns nothing when the site's bank is missing from the network", async () => {
    get.mockResolvedValue({ data: { networkKey: "key", siteAssetBankId: 3, banks: [bank(1, [holding()])] } });

    await expect(getSettlementStockpile(5)).resolves.toEqual([]);
  });
});
