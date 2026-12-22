using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.BackendContracts.Domestic.GetEdicts;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Domestic.Handlers;

/// <summary>
/// Returns the calling player's edicts for the Domestic Advisor's Edicts page: their Forces' ration, and the ration of each kind of people they hold.
/// </summary>
/// <remarks>
/// Civilians are always listed. A subjugated status and nationality is listed once while the player holds any of it in a Settlement, whatever Round it was taken
/// in; a stored ration for a group no longer held is kept but not listed. No row means a full ration.
/// </remarks>
public record GetEdictsRequest(int PlayerId) : IRequest<ServiceResult<GetEdictsResult>>;

internal class GetEdictsHandler(
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<GetEdictsRequest, ServiceResult<GetEdictsResult>>
{
    public async Task<ServiceResult<GetEdictsResult>> Handle(GetEdictsRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        int civiliansAssetId = await PopulationAssetCodes.GetCiviliansAssetIdAsync(context, cancelToken);

        Ration forceRation = await context.PlayerEdicts
            .Where(edicts => edicts.PlayerId == request.PlayerId)
            .Select(edicts => (Ration?)edicts.ForceRation)
            .SingleOrDefaultAsync(cancelToken) ?? Ration.Full;

        Dictionary<(int AssetId, int NationalityPlayerId), Ration> rationByGroup = await context.PlayerPopulationRations
            .Where(row => row.PlayerId == request.PlayerId)
            .ToDictionaryAsync(row => (row.AssetId, row.NationalityPlayerId), row => row.Ration, cancelToken);

        var civilians = await context.Players
            .Where(player => player.Id == request.PlayerId)
            .Select(player => new
            {
                AssetName = context.Assets.Where(asset => asset.Id == civiliansAssetId).Select(asset => asset.DisplayName).Single(),
                player.FactionName
            })
            .SingleAsync(cancelToken);

        var held = await context.PopulationSegments
            .Where(segment => segment.AssetBank.PlayerId == request.PlayerId)
            .Where(segment => segment.AssetBank.Kind == AssetBankKind.Settlement)
            .Where(segment => segment.AssetId != civiliansAssetId)
            .Where(segment => segment.HealthyCount + segment.SickCount > 0)
            .Select(segment => new
            {
                segment.AssetId,
                AssetName = segment.Asset.DisplayName,
                segment.Asset.SortOrder,
                segment.NationalityPlayerId,
                NationalityName = segment.Nationality.FactionName
            })
            .Distinct()
            .ToListAsync(cancelToken);

        List<PopulationRationView> populations =
        [
            new PopulationRationView
            {
                AssetId = civiliansAssetId,
                AssetName = civilians.AssetName,
                NationalityPlayerId = request.PlayerId,
                NationalityName = civilians.FactionName,
                IsCivilians = true,
                Ration = rationByGroup.GetValueOrDefault((civiliansAssetId, request.PlayerId), Ration.Full)
            },
            .. held
                .OrderBy(group => group.SortOrder)
                .ThenBy(group => group.AssetId)
                .ThenBy(group => group.NationalityPlayerId)
                .Select(group => new PopulationRationView
                {
                    AssetId = group.AssetId,
                    AssetName = group.AssetName,
                    NationalityPlayerId = group.NationalityPlayerId,
                    NationalityName = group.NationalityName,
                    IsCivilians = false,
                    Ration = rationByGroup.GetValueOrDefault((group.AssetId, group.NationalityPlayerId), Ration.Full)
                })
        ];

        return ServiceResult<GetEdictsResult>.Succeed(new GetEdictsResult { ForceRation = forceRation, Populations = populations });
    }
}
