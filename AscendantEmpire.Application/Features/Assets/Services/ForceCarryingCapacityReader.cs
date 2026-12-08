using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <inheritdoc cref="IForceCarryingCapacityReader" />
internal sealed class ForceCarryingCapacityReader(IPlayerCarryingCapacityReader playerCarryingCapacityReader) : IForceCarryingCapacityReader
{
    public async Task<IReadOnlyDictionary<int, ForceCarryingCapacity>> GetForForcesAsync(
        AscendantEmpireContext context,
        IReadOnlyCollection<int> forceIds,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(forceIds);

        int[] distinctForceIds = [.. forceIds.Distinct()];

        if (distinctForceIds.Length == 0)
        {
            return new Dictionary<int, ForceCarryingCapacity>();
        }

        // The design figure and the load in one read. The load is a correlated sum rather than a second query so that a caller promising a fixed query
        // count keeps its promise, and every column here is a scalar off the compiled snapshot - see docs/testing.md.
        var rows = await context.UnitInstances
            .AsNoTracking()
            .Where(force => distinctForceIds.Contains(force.Id))
            .Select(force => new
            {
                force.Id,
                force.PlayerId,
                force.HealthyCount,
                CompiledCapacityRaw = force.UnitTemplate.Compiled!.CarryingCapacity,
                // Quantity alone, matching AssetBankCapacityService: a reserved amount still occupies the space it sits in. A null weight means the Asset
                // cannot be carried, which the credit path refuses outright, so this coalesce is for a row that predates its Asset's weight.
                CarriedWeightRaw = context.AssetBankBalances
                    .Where(balance => balance.Bank.UnitInstanceId == force.Id)
                    .Sum(balance => balance.Quantity * (balance.Asset.CarryingWeight ?? 0) / ScaledAmount.Scale)
            })
            .ToListAsync(cancelToken);

        var modifiersByPlayerId = new Dictionary<int, PlayerCarryingCapacityModifiers>();

        foreach (int playerId in rows.Select(row => row.PlayerId).Distinct())
        {
            modifiersByPlayerId[playerId] = await playerCarryingCapacityReader.GetModifiersAsync(context, playerId, cancelToken);
        }

        return rows.ToDictionary(
            row => row.Id,
            row =>
            {
                PlayerCarryingCapacityModifiers modifiers = modifiersByPlayerId[row.PlayerId];
                var compiledCapacity = ScaledAmount.FromRaw(row.CompiledCapacityRaw);

                return new ForceCarryingCapacity(
                    PerIndividualRaw: modifiers.CalculatePerIndividual(compiledCapacity).RawValue,
                    CapacityRaw: modifiers.CalculateCapacity(compiledCapacity, row.HealthyCount).RawValue,
                    CarriedWeightRaw: row.CarriedWeightRaw);
            });
    }
}
