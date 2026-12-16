using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;
using AscendantEmpire.Application.Features.Maps.CampaignMaps.Services;
using AscendantEmpire.Application.Features.Maps.TileAssets.Classes;
using AscendantEmpire.Application.Features.Maps.TileAssets.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.BackendContracts.TileAssets.GetPlayerTileAssets;
using AscendantEmpire.Domain.Entities.Games;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Maps.TileAssets.Handlers;

public record GetPlayerTileAssetsRequest(int GameId, int PlayerId) : IRequest<ServiceResult<PlayerTileAssets>>;

internal class GetPlayerTileAssetsRequestValidator : Validator<GetPlayerTileAssetsRequest>
{
    public GetPlayerTileAssetsRequestValidator()
    {
        RuleFor(x => x.GameId)
            .GreaterThan(0).WithMessage("Game Id is required.");

        RuleFor(x => x.PlayerId)
            .GreaterThan(0).WithMessage("Player Id is required.");
    }
}

/// <summary>
/// The piles of dropped Assets one Player knows of: live on the tiles they watch, remembered everywhere else.
/// </summary>
/// <remarks>
/// <para>
/// A pile is the truth in <see cref="TileAsset"/>; what a Player knows is a snapshot in <see cref="PlayerKnownTileAsset"/>. This read is what refreshes it:
/// for every tile in live sight the Player's memory is replaced with what is there now, an empty tile included, so a pile picked up while they watched is
/// forgotten. Every other tile answers from memory, which may be stale - that is the point of it.
/// </para>
/// <para>
/// The refresh lives here rather than in the campaign-map read: this read already works out live sight, and its query sits under the map-resources key, so
/// every order that could change a pile refetches it. Sight held only between two of these reads - a tile glimpsed mid-path - is not remembered until F-28
/// records sight as it happens.
/// </para>
/// </remarks>
internal class GetPlayerTileAssetsHandler(
    ILogger<GetPlayerTileAssetsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    ISightDataReader sightDataReader,
    IFieldOfViewService fieldOfViewService,
    ITileAssetReader tileAssetReader
) : IRequestHandler<GetPlayerTileAssetsRequest, ServiceResult<PlayerTileAssets>>
{
    public async Task<ServiceResult<PlayerTileAssets>> Handle(GetPlayerTileAssetsRequest request, CancellationToken cancelToken)
    {
        var validator = new GetPlayerTileAssetsRequestValidator();
        ValidationResult validationResult = validator.Validate(request);

        if (validationResult.IsValid == false)
        {
            IEnumerable<string> errors = validationResult.Errors.Select(e => e.ErrorMessage);
            string error = $"Validation failed for {nameof(GetPlayerTileAssetsRequest)}.";
            logger.LogWarning("Validation failed for {Request}: {Errors}", nameof(GetPlayerTileAssetsRequest), string.Join("; ", errors));

            return ServiceResult<PlayerTileAssets>.Fail(errors.Prepend(error));
        }

        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        CampaignMapGeometry? geometry = await sightDataReader.GetGeometryAsync(context, request.GameId, cancelToken);

        if (geometry is null)
        {
            logger.LogWarning("Game Id {GameId} was not found while reading tile assets for Player Id {PlayerId}.", request.GameId, request.PlayerId);

            return ServiceResult<PlayerTileAssets>.NotFound($"Game Id {request.GameId} was not found while reading the Player's tile assets.");
        }

        ServiceResult<IReadOnlyCollection<ObserverFieldOfView>> fieldOfViewResult =
            await fieldOfViewService.GetPlayerFieldOfViewAsync(request.GameId, request.PlayerId, geometry, cancelToken);

        if (fieldOfViewResult.HasSucceeded == false)
        {
            const string error = "Error working out what a Player's Observers can see while reading their tile assets.";
            logger.LogWarning("Could not work out Player Id {PlayerId}'s field of view while reading their tile assets: {Errors}",
                request.PlayerId, string.Join("; ", fieldOfViewResult.Errors));

            return ServiceResult<PlayerTileAssets>.Fail(fieldOfViewResult.Errors.Prepend(error));
        }

        int[] observedTileIds = [.. fieldOfViewResult.SuccessValue!.SelectMany(view => view.SeenTiles).Select(tile => tile.CampaignMapId).Distinct()];

        IReadOnlyDictionary<int, IReadOnlyCollection<TileAssetPile>> liveByTileId =
            await tileAssetReader.GetForTilesAsync(context, request.GameId, observedTileIds, cancelToken);

        List<TileAssetPile> livePiles = [.. liveByTileId.Values.SelectMany(piles => piles)];

        List<PlayerKnownTileAsset> memory = await context.PlayerKnownTileAssets
            .Where(known => known.GameId == request.GameId && known.PlayerId == request.PlayerId)
            .ToListAsync(cancelToken);

        // Diffed rather than replaced, so a refetch that changes nothing writes nothing and two reads at once do not delete the same rows.
        Dictionary<(int CampaignMapId, int AssetId), PlayerKnownTileAsset> rememberedInSight = memory
            .Where(known => observedTileIds.Contains(known.CampaignMapId))
            .ToDictionary(known => (known.CampaignMapId, known.AssetId));

        foreach (TileAssetPile pile in livePiles)
        {
            if (rememberedInSight.Remove((pile.CampaignMapId, pile.AssetId), out PlayerKnownTileAsset? remembered))
            {
                if (remembered.Quantity != pile.QuantityRaw)
                {
                    remembered.Quantity = pile.QuantityRaw;
                }

                continue;
            }

            context.PlayerKnownTileAssets.Add(new PlayerKnownTileAsset
            {
                GameId = request.GameId,
                PlayerId = request.PlayerId,
                CampaignMapId = pile.CampaignMapId,
                AssetId = pile.AssetId,
                Quantity = pile.QuantityRaw
            });
        }

        // Whatever is left was remembered on a tile in sight and is no longer there.
        context.PlayerKnownTileAssets.RemoveRange(rememberedInSight.Values);

        await context.SaveChangesAsync(cancelToken);

        var known = livePiles
            .Select(pile => (pile.CampaignMapId, pile.AssetId, pile.QuantityRaw, IsObserved: true))
            .Concat(memory
                .Where(row => !observedTileIds.Contains(row.CampaignMapId))
                .Select(row => (row.CampaignMapId, row.AssetId, QuantityRaw: row.Quantity, IsObserved: false)))
            .Select(pile => (Pile: pile, Coord: geometry.GetCoord(pile.CampaignMapId)))
            .OrderBy(row => row.Coord.Y)
            .ThenBy(row => row.Coord.X)
            .ThenBy(row => row.Pile.AssetId)
            .ToList();

        int[] assetIds = [.. known.Select(row => row.Pile.AssetId).Distinct()];

        List<PlayerTileAssetDescription> assets = await context.Assets
            .AsNoTracking()
            .Where(asset => assetIds.Contains(asset.Id))
            .OrderBy(asset => asset.Id)
            .Select(asset => new PlayerTileAssetDescription { Id = asset.Id, DisplayName = asset.DisplayName, IconPath = asset.IconPath })
            .ToListAsync(cancelToken);

        return ServiceResult<PlayerTileAssets>.Succeed(new PlayerTileAssets
        {
            Piles =
            [
                .. known.Select(row => new PlayerTileAssetEntry
                {
                    X = row.Coord.X,
                    Y = row.Coord.Y,
                    AssetId = row.Pile.AssetId,
                    Quantity = (int)ScaledAmount.FromRaw(row.Pile.QuantityRaw).ToWholeRoundedDown(),
                    IsObserved = row.Pile.IsObserved
                })
            ],
            Assets = assets
        });
    }
}
