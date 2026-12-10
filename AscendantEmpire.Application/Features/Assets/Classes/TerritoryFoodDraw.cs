using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// One Force on its own Settlement territory about to eat out of the Settlement banks within reach.
/// </summary>
/// <param name="FoodSupplySetId">The food <c>SupplySet</c> compiled onto the Force's design.</param>
/// <param name="Need">The rations wanted this Turn.</param>
/// <param name="SettlementId">The Settlement whose territory the tile is, which is drawn on first and then its network.</param>
internal sealed record TerritoryFoodDraw(int UnitInstanceId, int FoodSupplySetId, ScaledAmount Need, int SettlementId);
