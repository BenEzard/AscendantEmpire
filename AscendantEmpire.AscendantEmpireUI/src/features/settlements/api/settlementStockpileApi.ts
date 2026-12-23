import { http } from "@/api/http";
import type { AssetGradeName } from "@/features/game/api/playerAssetsApi";

/** How much of one asset a settlement's own bank holds, as a whole number rounded down. */
export interface SettlementHolding {
  assetId: number;
  assetCode: string;
  displayName: string;
  iconPath: string;
  assetGrade: AssetGradeName;
  assetGroupId: number | null;
  quantity: number;
}

interface AssetBankHoldingsWireDto {
  assetBankId: number;
  settlementId: number;
  networkKey: string;
  holdings: SettlementHolding[];
}

interface AssetNetworkHoldingsWireDto {
  networkKey: string;
  siteAssetBankId: number;
  banks: AssetBankHoldingsWireDto[];
}

/**
 * What one of the player's settlements holds in its own bank, leaving out the rest of its road network and anything it holds none of.
 *
 * The game and player come from the game token. Holdings come back in the API's display order.
 */
export async function getSettlementStockpile(settlementId: number): Promise<SettlementHolding[]> {
  const { data } = await http.get<AssetNetworkHoldingsWireDto>(`/player/asset-banks/${settlementId}`);

  const siteBank = data.banks.find((bank) => bank.assetBankId === data.siteAssetBankId);

  return (siteBank?.holdings ?? []).filter((holding) => holding.quantity > 0);
}
