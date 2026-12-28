using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Units;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <inheritdoc cref="ICargoDivisionService" />
internal sealed class CargoDivisionService(
    IForceCarryingCapacityReader carryingCapacityReader,
    IAssetBankProvisioningService provisioningService,
    IAssetBankCargoService cargoService
) : ICargoDivisionService
{
    /// <inheritdoc />
    public async Task<ServiceResultBase> DivideAsync(
        AscendantEmpireContext context,
        UnitInstance original,
        IReadOnlyCollection<UnitInstance> newUnits,
        CancellationToken cancelToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(original);
        ArgumentNullException.ThrowIfNull(newUnits);

        AssetBank? originalBank = await context.AssetBanks.FirstOrDefaultAsync(bank => bank.UnitInstanceId == original.Id, cancelToken);

        if (originalBank is null)
        {
            return ServiceResultBase.Succeed();
        }

        List<CarriedAsset> cargo = await context.AssetBankBalances
            .AsNoTracking()
            .Where(balance => balance.AssetBankId == originalBank.Id && balance.Quantity > 0)
            .OrderBy(balance => balance.AssetId)
            .Select(balance => new CarriedAsset(balance.AssetId, balance.Quantity, balance.Asset.CarryingWeight))
            .ToListAsync(cancelToken);

        if (cargo.Count == 0)
        {
            return ServiceResultBase.Succeed();
        }

        IReadOnlyDictionary<int, ForceCarryingCapacity> capacityByUnitId = await carryingCapacityReader.GetForForcesAsync(context, [original.Id], cancelToken);
        long capacityPerTroopRaw = capacityByUnitId.GetValueOrDefault(original.Id, ForceCarryingCapacity.None).PerIndividualRaw;

        List<List<CargoCredit>> shares = CargoShareRules.Share(
            cargo,
            healthyBeforeSplit: original.HealthyCount + newUnits.Sum(unit => unit.HealthyCount),
            [.. newUnits.Select(unit => unit.HealthyCount)],
            capacityPerTroopRaw);

        ServiceResultBase debitResult = await cargoService.DebitAsync(
            context,
            originalBank,
            [.. shares.SelectMany(credits => credits).Select(credit => new CargoDebit(credit.AssetId, credit.RawQuantity))],
            cancelToken);

        if (debitResult.HasSucceeded == false)
        {
            return debitResult;
        }

        foreach ((UnitInstance unit, List<CargoCredit> credits) in newUnits.Zip(shares).Where(entry => entry.Second.Count > 0))
        {
            ServiceResult<AssetBank> bankResult = await provisioningService.ProvisionForUnitAsync(context, unit, cancelToken);

            if (bankResult.HasSucceeded == false || bankResult.SuccessValue is null)
            {
                return bankResult;
            }

            ScaledAmount capacity = ForceCarryingCapacityCalculator.CalculateForceCapacity(ScaledAmount.FromRaw(capacityPerTroopRaw), unit.HealthyCount);
            ServiceResultBase creditResult = await cargoService.CreditAsync(context, bankResult.SuccessValue, credits, capacity, cancelToken);

            if (creditResult.HasSucceeded == false)
            {
                return creditResult;
            }
        }

        return ServiceResultBase.Succeed();
    }
}
