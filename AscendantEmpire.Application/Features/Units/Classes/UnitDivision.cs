using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>
/// Turns a divided Unit into its pieces: the original keeps one, and the rest become new Units of the same people and design.
/// </summary>
/// <remarks>
/// Every piece's <c>InitialStrength</c> is its own full size, so none of them reads as having lost the troops the others took. Splitting costs the whole
/// Turn, so none of them has movement left. Commands are the caller's to assign.
/// </remarks>
internal static class UnitDivision
{
    public const string FORCE_CHANGED_ERROR = "The force has changed since you gave this order, so it was not split.";

    /// <summary>
    /// Takes the movement of every Unit in the database, or returns false when any of them has changed since it was read.
    /// </summary>
    /// <remarks>
    /// Call it inside the split's transaction, before anything is divided, and roll back on false. It locks the rows, so a second split of the same Force
    /// waits for the first and is then refused, instead of dividing the same troops twice.
    /// </remarks>
    public static async Task<bool> TryClaimAsync(AscendantEmpireContext context, IEnumerable<UnitInstance> units, CancellationToken cancelToken)
    {
        // Always in the same order, so two splits cannot each hold a row the other needs.
        foreach (UnitInstance unit in units.OrderBy(unit => unit.Id))
        {
            int claimed = await context.UnitInstances
                .Where(current => current.Id == unit.Id && current.CommandId == unit.CommandId)
                .Where(current => current.HealthyCount == unit.HealthyCount && current.InjuredCount == unit.InjuredCount)
                .Where(current => current.CampaignMovementRemaining == unit.CampaignMovementRemaining)
                .ExecuteUpdateAsync(set => set.SetProperty(current => current.CampaignMovementRemaining, 0), cancelToken);

            if (claimed == 0)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Reduces the original Unit to the piece it keeps.</summary>
    public static void Reduce(UnitInstance original, int size, PieceTroops troops)
    {
        original.InitialStrength = size;
        original.HealthyCount = troops.Healthy;
        original.InjuredCount = troops.Injured;
        original.CampaignMovementRemaining = 0;
    }

    /// <summary>Builds the new Unit for a piece cut from the original, with no name and in no Command.</summary>
    public static UnitInstance CreatePiece(UnitInstance original, int size, PieceTroops troops)
    {
        return new UnitInstance
        {
            GameId = original.GameId,
            PlayerId = original.PlayerId,
            PopulationAssetId = original.PopulationAssetId,
            NationalityPlayerId = original.NationalityPlayerId,
            ControlledSinceRound = original.ControlledSinceRound,
            CampaignMapTileId = original.CampaignMapTileId,
            HomeSettlementId = original.HomeSettlementId,
            UnitTemplateId = original.UnitTemplateId,
            InitialStrength = size,
            HealthyCount = troops.Healthy,
            InjuredCount = troops.Injured,
            CampaignMovementRemaining = 0,
            CampaignMovementAtTurnStart = original.CampaignMovementAtTurnStart,
            CampaignMovementAtModeEntry = original.CampaignMovementAtModeEntry,
            CampaignMovementReplenishedOnRound = original.CampaignMovementReplenishedOnRound
        };
    }
}
