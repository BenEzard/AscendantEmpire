import type { AssetGradeName } from "@/features/game/api/playerAssetsApi";

const GRADE_RANK: Record<AssetGradeName, number> = { None: 0, Low: 1, Medium: 2, High: 3 };

interface NamedAsset {
  displayName: string;
  assetGrade: AssetGradeName;
}

/** Orders assets alphabetically. Every grade of a graded asset shares one name, so grade breaks the tie. */
export function compareAssetNames(left: NamedAsset, right: NamedAsset): number {
  return left.displayName.localeCompare(right.displayName) || GRADE_RANK[left.assetGrade] - GRADE_RANK[right.assetGrade];
}
