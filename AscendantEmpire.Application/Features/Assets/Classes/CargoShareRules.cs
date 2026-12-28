using AscendantEmpire.Application.Helpers.ScaledNumerics;

namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>One Asset a Unit is carrying when it is divided.</summary>
/// <param name="CarryingWeightRaw">Null when the Asset cannot be carried, so it can never be credited to another Unit.</param>
internal sealed record CarriedAsset(int AssetId, long QuantityRaw, long? CarryingWeightRaw);

/// <summary>
/// What each new Unit takes of the cargo when a Unit is divided.
/// </summary>
/// <remarks>
/// Shares go by healthy troops, since only they carry, and round down so that whatever is left stays with the original Unit.
/// See <c>docs/design/units/military-organisation.md</c>, "Splitting and merging".
/// </remarks>
internal static class CargoShareRules
{
    /// <summary>Works out the credits for each new Unit, in the order given. A Unit that takes nothing gets an empty list.</summary>
    /// <param name="healthyBeforeSplit">The healthy troops of the original Unit before it was divided.</param>
    public static List<List<CargoCredit>> Share(
        IReadOnlyCollection<CarriedAsset> cargo,
        int healthyBeforeSplit,
        IReadOnlyCollection<int> newUnitHealthyCounts,
        long capacityPerTroopRaw)
    {
        return [.. newUnitHealthyCounts.Select(healthyCount => ShareForUnit(cargo, healthyBeforeSplit, healthyCount, capacityPerTroopRaw))];
    }

    private static List<CargoCredit> ShareForUnit(IReadOnlyCollection<CarriedAsset> cargo, int healthyBeforeSplit, int healthyCount, long capacityPerTroopRaw)
    {
        if (healthyBeforeSplit <= 0 || healthyCount <= 0)
        {
            return [];
        }

        List<(int AssetId, Int128 Quantity, long Weight)> shares =
        [
            .. cargo
                .Where(asset => asset.CarryingWeightRaw is not null)
                .Select(asset => (asset.AssetId, (Int128)asset.QuantityRaw * healthyCount / healthyBeforeSplit, asset.CarryingWeightRaw!.Value))
        ];

        // Compared before dividing by the scale, or rounding could still leave the Unit over its capacity.
        Int128 weight = shares.Aggregate(Int128.Zero, (total, share) => total + (share.Quantity * share.Weight));
        Int128 limit = (Int128)capacityPerTroopRaw * healthyCount * ScaledAmount.Scale;

        return
        [
            .. shares
                .Select(share => new CargoCredit(
                    share.AssetId,
                    (long)(weight > limit && share.Weight > 0 ? share.Quantity * limit / weight : share.Quantity)))
                .Where(credit => credit.RawQuantity > 0)
        ];
    }
}
