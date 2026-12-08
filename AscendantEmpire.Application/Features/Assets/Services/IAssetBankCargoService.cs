using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Assets;

namespace AscendantEmpire.Application.Features.Assets.Services;

/// <summary>
/// Moves Assets into and out of a Force's cargo, and is the only route by which either happens.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why not <see cref="IAssetBankCreditService"/>.</b> That service places a credit across the network a Settlement sits in, levelling it across the banks
/// holding least and clamping each to what that Settlement can store - and it filters cargo out of every route on purpose, because production must never
/// land in a load and a Force standing inside a Settlement must not fill its storehouse. None of its three mechanisms has anything to say about cargo: a
/// unit bank is a network of one, has no Settlement for a capacity to bind to, and takes what it is given whole. Threading a second mode through it would
/// put the exclusion rule and the thing it excludes in one class.
/// </para>
/// <para>
/// <b>Bounded by the Force's Carrying Capacity</b>, which the caller supplies: a credit that would put the hold over budget is refused whole rather than
/// clamped, because the one path that takes off a tile has already bounded its share and a short credit would leave the tile charged for what did not fit.
/// Enforcement on the credit path only, matching the settlement rule - a hold already over budget keeps what it has and simply cannot add.
/// </para>
/// <para>
/// <b>Works on the caller's context and does not save</b>, so a capture provisions the bank and credits it in one unit of work - the same contract
/// <see cref="IAssetBankProvisioningService"/> keeps.
/// </para>
/// <para>See "Force cargo" in <c>docs/design/asset-banks.md</c>.</para>
/// </remarks>
internal interface IAssetBankCargoService
{
    /// <summary>
    /// Stages every credit into the bank, adding a balance row for an Asset it is not carrying yet.
    /// </summary>
    /// <param name="bank">
    /// The cargo bank to load, from <see cref="IAssetBankProvisioningService.ProvisionForUnitAsync"/>. It may still be unsaved, in which case the balances
    /// are joined through its navigation and EF picks up the generated key on the caller's save.
    /// </param>
    /// <param name="credits">
    /// What is arriving. Several credits of one Asset are added together, so a caller taking the same Asset from two sources need not pool them first. A
    /// credit of nothing or less is ignored rather than refused: a yield whose share rounded away to nothing is an ordinary outcome, not a caller error.
    /// </param>
    /// <param name="capacity">
    /// The Force's whole Carrying Capacity, its Player's technologies already applied, from <see cref="IForceCarryingCapacityReader"/>. What the hold is
    /// already carrying is weighed here rather than passed in, so no caller can hand over a stale load figure.
    /// </param>
    /// <returns>
    /// <c>InternalServerError</c> when the bank is not a cargo bank, or when an arriving Asset has no Carrying Weight and so cannot be carried at all.
    /// Crediting a Settlement's stockpile through here would bypass its capacity entirely, so it is refused rather than quietly allowed. A plain failure
    /// when the credit would not fit.
    /// </returns>
    Task<ServiceResultBase> CreditAsync(
        AscendantEmpireContext context,
        AssetBank bank,
        IReadOnlyCollection<CargoCredit> credits,
        ScaledAmount capacity,
        CancellationToken cancelToken = default);

    /// <summary>
    /// Takes every debit out of the hold, deleting a balance the debit empties.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Unbounded by capacity</b>, for the reason the credit is bounded by it: a hold only ever gets lighter here, and a load already over budget has to be
    /// able to shed weight. There is no levelling and no network - a Force's cargo is one bank, and what leaves it leaves that bank.
    /// </para>
    /// <para>
    /// Where it goes is the caller's business. Handing goods to another Force is a debit here and a credit there in one unit of work; discarding them is a
    /// debit alone, which destroys them until dropping leaves a pile on the tile (F-39).
    /// </para>
    /// </remarks>
    /// <param name="debits">
    /// What is leaving. Several debits of one Asset are added together. A debit of nothing or less is ignored rather than refused, matching the credit.
    /// </param>
    /// <returns>
    /// <c>InternalServerError</c> when the bank is not a cargo bank. A plain failure when the hold does not contain what a debit asks for, which is refused
    /// whole rather than taking what is there: a caller asking for more than is held is working from a stale view, not shedding a load.
    /// </returns>
    Task<ServiceResultBase> DebitAsync(
        AscendantEmpireContext context,
        AssetBank bank,
        IReadOnlyCollection<CargoDebit> debits,
        CancellationToken cancelToken = default);
}
