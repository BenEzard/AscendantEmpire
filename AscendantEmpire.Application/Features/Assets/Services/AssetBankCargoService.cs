using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <inheritdoc cref="IAssetBankCargoService" />
internal sealed class AssetBankCargoService(ILogger<AssetBankCargoService> logger) : IAssetBankCargoService
{
    public async Task<ServiceResultBase> CreditAsync(
        AscendantEmpireContext context,
        AssetBank bank,
        IReadOnlyCollection<CargoCredit> credits,
        ScaledAmount capacity,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(credits);

        if (bank.Kind != AssetBankKind.Unit)
        {
            string error = $"Asset Bank Id {bank.Id} is a {bank.Kind} bank, so it cannot be loaded as cargo.";
            logger.LogError("Asked to credit cargo into Asset Bank Id {AssetBankId}, which is a {Kind} bank.", bank.Id, bank.Kind);

            return InternalServerError(error);
        }

        // Several credits of one Asset are one arrival, so they are pooled before any row is touched. Non-positive amounts drop out here: a yield whose
        // share rounded away to nothing should leave no balance row behind.
        Dictionary<int, long> arrivingByAssetId = credits
            .Where(credit => credit.RawQuantity > 0)
            .GroupBy(credit => credit.AssetId)
            .ToDictionary(group => group.Key, group => group.Sum(credit => credit.RawQuantity));

        if (arrivingByAssetId.Count == 0)
        {
            return Succeed();
        }

        List<AssetBankBalance> balances = await ReadBalancesAsync(context, bank, cancelToken);

        Dictionary<int, long?> weightByAssetId = await ReadCarryingWeightsAsync(
            context,
            [.. arrivingByAssetId.Keys.Concat(balances.Select(balance => balance.AssetId))],
            cancelToken);

        // Null means the Asset can never be carried, so there is no weight at which it would fit. A catalogue fault rather than a game state: the reader
        // that decides what a Force may take from drops such a yield before any of this.
        int[] uncarriableAssetIds = [.. arrivingByAssetId.Keys.Where(assetId => weightByAssetId.GetValueOrDefault(assetId) is null).Order()];

        if (uncarriableAssetIds.Length > 0)
        {
            // This code SHOULD be unreachable, because the reader that decides what a Force may take from drops such a yield before any of this.
            string error = $"Asset Id(s) {string.Join(", ", uncarriableAssetIds)} have no Carrying Weight, so they cannot be loaded as cargo.";
            logger.LogError(
                "Asked to credit Asset Id(s) {AssetIds} into Asset Bank Id {AssetBankId}, which have no Carrying Weight and so cannot be carried.",
                string.Join(", ", uncarriableAssetIds), bank.Id);

            return InternalServerError(error);
        }

        long arrivingWeightRaw = arrivingByAssetId.Sum(arriving => WeightOf(weightByAssetId, arriving.Key, arriving.Value));
        long carriedWeightRaw = balances.Sum(balance => WeightOf(weightByAssetId, balance.AssetId, balance.Quantity));

        if (carriedWeightRaw + arrivingWeightRaw > capacity.RawValue)
        {
            const string error = "That force cannot carry any more than it already is.";
            logger.LogInformation(
                "Refused a cargo credit of {ArrivingWeight} into Asset Bank Id {AssetBankId}, carried by Unit Instance Id {UnitInstanceId}: it carries {CarriedWeight} of a capacity of {Capacity}.",
                ScaledAmount.FromRaw(arrivingWeightRaw).ToDecimal(),
                bank.Id,
                bank.UnitInstanceId,
                ScaledAmount.FromRaw(carriedWeightRaw).ToDecimal(),
                capacity.ToDecimal());

            return Fail(error);
        }

        Dictionary<int, AssetBankBalance> balanceByAssetId = balances
            .Where(balance => arrivingByAssetId.ContainsKey(balance.AssetId))
            .ToDictionary(balance => balance.AssetId);

        // Ascending Asset id, so the same credits against the same bank always stage the same rows in the same order.
        foreach ((int assetId, long raw) in arrivingByAssetId.OrderBy(entry => entry.Key))
        {
            if (balanceByAssetId.TryGetValue(assetId, out AssetBankBalance? balance))
            {
                balance.Quantity += raw;

                continue;
            }

            var created = new AssetBankBalance
            {
                AssetId = assetId,
                Quantity = raw
            };

            // The navigation rather than the id, because a bank provisioned in this same unit of work has not been given one yet.
            if (bank.Id == 0)
            {
                created.Bank = bank;
            }
            else
            {
                created.AssetBankId = bank.Id;
            }

            context.AssetBankBalances.Add(created);
            balanceByAssetId[assetId] = created;
        }

        logger.LogInformation(
            "Staged {CreditCount} cargo credit(s) weighing {ArrivingWeight} into Asset Bank Id {AssetBankId}, carried by Unit Instance Id {UnitInstanceId}.",
            arrivingByAssetId.Count, ScaledAmount.FromRaw(arrivingWeightRaw).ToDecimal(), bank.Id, bank.UnitInstanceId);

        return Succeed();
    }

    public async Task<ServiceResultBase> DebitAsync(
        AscendantEmpireContext context,
        AssetBank bank,
        IReadOnlyCollection<CargoDebit> debits,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(bank);
        ArgumentNullException.ThrowIfNull(debits);

        if (bank.Kind != AssetBankKind.Unit)
        {
            string error = $"Asset Bank Id {bank.Id} is a {bank.Kind} bank, so it cannot be unloaded as cargo.";
            logger.LogError("Asked to debit cargo out of Asset Bank Id {AssetBankId}, which is a {Kind} bank.", bank.Id, bank.Kind);

            return InternalServerError(error);
        }

        Dictionary<int, long> leavingByAssetId = debits
            .Where(debit => debit.RawQuantity > 0)
            .GroupBy(debit => debit.AssetId)
            .ToDictionary(group => group.Key, group => group.Sum(debit => debit.RawQuantity));

        if (leavingByAssetId.Count == 0)
        {
            return Succeed();
        }

        List<AssetBankBalance> balances = await ReadBalancesAsync(context, bank, cancelToken);
        Dictionary<int, AssetBankBalance> balanceByAssetId = balances.ToDictionary(balance => balance.AssetId);

        // Checked before a single row is touched, so a refusal leaves the hold exactly as it was rather than part-unloaded.
        int[] shortAssetIds =
        [
            .. leavingByAssetId
                .Where(leaving => (balanceByAssetId.GetValueOrDefault(leaving.Key)?.Quantity ?? 0) < leaving.Value)
                .Select(leaving => leaving.Key)
                .Order()
        ];

        if (shortAssetIds.Length > 0)
        {
            const string error = "That force is no longer carrying what the order says it is.";
            logger.LogInformation(
                "Refused a cargo debit of Asset Id(s) {AssetIds} out of Asset Bank Id {AssetBankId}, carried by Unit Instance Id {UnitInstanceId}: it is not carrying that much.",
                string.Join(", ", shortAssetIds), bank.Id, bank.UnitInstanceId);

            return Fail(error);
        }

        foreach ((int assetId, long raw) in leavingByAssetId.OrderBy(entry => entry.Key))
        {
            AssetBankBalance balance = balanceByAssetId[assetId];
            balance.Quantity -= raw;

            // An emptied balance is deleted rather than left as a zero, as every other debit does: a missing row and a zero row mean the same thing to every
            // reader. ReservedQuantity is checked as well, because a reserve is the one thing a row can hold that unloading never reaches.
            if (balance.Quantity == 0 && balance.ReservedQuantity == 0)
            {
                context.AssetBankBalances.Remove(balance);
            }
        }

        logger.LogInformation(
            "Staged {DebitCount} cargo debit(s) out of Asset Bank Id {AssetBankId}, carried by Unit Instance Id {UnitInstanceId}.",
            leavingByAssetId.Count, bank.Id, bank.UnitInstanceId);

        return Succeed();
    }

    /// <summary>
    /// What a quantity of one Asset weighs, counting an Asset of unknown weight as weightless.
    /// </summary>
    /// <remarks>
    /// Only ever reached for an Asset already in the hold.
    /// </remarks>
    private static long WeightOf(IReadOnlyDictionary<int, long?> weightByAssetId, int assetId, long quantityRaw)
    {
        return ForceCarryingCapacityCalculator.CalculateWeightRaw(quantityRaw, weightByAssetId.GetValueOrDefault(assetId) ?? 0);
    }

    /// <summary>
    /// The Carrying Weight of each Asset named, from the catalogue.
    /// </summary>
    private static async Task<Dictionary<int, long?>> ReadCarryingWeightsAsync(
        AscendantEmpireContext context,
        IEnumerable<int> assetIds,
        CancellationToken cancelToken)
    {
        int[] distinctAssetIds = [.. assetIds.Distinct()];

        return await context.Assets
            .AsNoTracking()
            .Where(asset => distinctAssetIds.Contains(asset.Id))
            .Select(asset => new { asset.Id, asset.CarryingWeight })
            .ToDictionaryAsync(asset => asset.Id, asset => asset.CarryingWeight, cancelToken);
    }

    /// <summary>
    /// Everything the bank holds, tracked and ready to be added to.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The whole hold rather than the arriving Assets alone, because the bound is a weight over everything carried and a load cannot be weighed from the
    /// rows that happen to be arriving.
    /// </para>
    /// <para>
    /// Rows already staged in the change tracker are folded in alongside the saved ones, since a query cannot see them and adding a second row for a pair
    /// the bank is already carrying would fail the composite key. An unsaved bank has no saved rows at all, so only the tracker is worth consulting.
    /// </para>
    /// </remarks>
    private static async Task<List<AssetBankBalance>> ReadBalancesAsync(
        AscendantEmpireContext context,
        AssetBank bank,
        CancellationToken cancelToken)
    {
        List<AssetBankBalance> balances = bank.Id == 0
            ? []
            : await context.AssetBankBalances
                .Where(balance => balance.AssetBankId == bank.Id)
                .ToListAsync(cancelToken);

        foreach (AssetBankBalance added in context.ChangeTracker
            .Entries<AssetBankBalance>()
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Entity))
        {
            bool belongsToThisBank = (bank.Id != 0 && added.AssetBankId == bank.Id) || ReferenceEquals(added.Bank, bank);

            if (belongsToThisBank && !balances.Contains(added))
            {
                balances.Add(added);
            }
        }

        return balances;
    }
}
