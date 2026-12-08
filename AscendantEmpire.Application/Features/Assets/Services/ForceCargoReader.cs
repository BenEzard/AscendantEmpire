using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <inheritdoc cref="IForceCargoReader" />
internal sealed class ForceCargoReader : IForceCargoReader
{
    public async Task<IReadOnlyDictionary<int, IReadOnlyCollection<ForceCargoStack>>> GetForForcesAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<int> forceIds,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(forceIds);

        int[] distinctForceIds = [.. forceIds.Distinct()];

        if (distinctForceIds.Length == 0)
        {
            return new Dictionary<int, IReadOnlyCollection<ForceCargoStack>>();
        }

        // Projected through the balance's own navigations, both of which are required, so EF expands them as inner joins and a stack with no Asset row
        // cannot appear. A null Carrying Weight means the Asset cannot be carried at all, which the credit path refuses outright, so a row holding one
        // predates its Asset's weight and is reported as weightless rather than dropped - the player is still carrying it.
        var rows = await context.AssetBankBalances
            .AsNoTracking()
            .Where(balance => balance.Bank.UnitInstanceId != null)
            .Where(balance => distinctForceIds.Contains(balance.Bank.UnitInstanceId!.Value))
            .Where(balance => balance.Quantity > 0)
            .Select(balance => new
            {
                ForceId = balance.Bank.UnitInstanceId!.Value,
                balance.AssetId,
                AssetDisplayName = balance.Asset.DisplayName,
                AssetIconPath = balance.Asset.IconPath,
                balance.Quantity,
                CarryingWeight = balance.Asset.CarryingWeight ?? 0
            })
            .ToListAsync(cancelToken);

        return rows
            .GroupBy(row => row.ForceId)
            .ToDictionary(
                force => force.Key,
                force => (IReadOnlyCollection<ForceCargoStack>)
                [
                    .. force
                        .OrderBy(row => row.AssetId)
                        .Select(row => new ForceCargoStack(
                            row.AssetId,
                            row.AssetDisplayName,
                            row.AssetIconPath,
                            row.Quantity,
                            row.CarryingWeight))
                ]);
    }
}
