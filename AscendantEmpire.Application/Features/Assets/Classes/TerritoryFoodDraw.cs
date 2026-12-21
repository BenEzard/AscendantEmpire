using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// One eater about to eat out of the Settlement banks within reach: a Force on its own Settlement territory, or a Settlement's people at their meal.
/// </summary>
/// <param name="EaterId">
/// The Force's id, or the Settlement's for its people. Draws are served in this order and the rations fed are keyed by it, so one call never mixes the two.
/// </param>
/// <param name="FoodSupplySetId">The food <c>SupplySet</c> the eater is fed from.</param>
/// <param name="Need">The rations wanted.</param>
/// <param name="SettlementId">The Settlement whose bank is drawn on first, and then its network.</param>
internal sealed record TerritoryFoodDraw(int EaterId, int FoodSupplySetId, ScaledAmount Need, int SettlementId);
