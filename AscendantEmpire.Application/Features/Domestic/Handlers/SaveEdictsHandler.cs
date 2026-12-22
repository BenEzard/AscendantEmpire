using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.BackendContracts.Domestic.SaveEdicts;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Assets;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace AscendantEmpire.Application.Features.Domestic.Handlers;

/// <summary>
/// Saves the calling player's edicts: their Forces' ration, and the ration of each status and nationality named. A group left out keeps what it had.
/// </summary>
/// <remarks>
/// Refused whole, with nothing written, if any ration is not a step, a group is named twice, an asset is not a population status, Civilians name another
/// nationality, a subjugated status names the player's own, or a nationality is not a player of the same game.
/// </remarks>
public record SaveEdictsRequest(int PlayerId, SaveEdictsDto Edicts) : IRequest<ServiceResultBase>;

internal class SaveEdictsHandler(
    ILogger<SaveEdictsHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<SaveEdictsRequest, ServiceResultBase>
{
    public async Task<ServiceResultBase> Handle(SaveEdictsRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        List<string> errors = await ValidateAsync(context, request, cancelToken);

        if (errors.Count > 0)
        {
            logger.LogWarning("Refused the edicts of Player Id {PlayerId}: {Errors}", request.PlayerId, string.Join("; ", errors));

            return ServiceResultBase.Fail(errors);
        }

        PlayerEdicts? edicts = await context.PlayerEdicts.SingleOrDefaultAsync(row => row.PlayerId == request.PlayerId, cancelToken);

        if (edicts is null)
        {
            edicts = new PlayerEdicts { PlayerId = request.PlayerId };
            context.PlayerEdicts.Add(edicts);
        }

        edicts.ForceRation = request.Edicts.ForceRation;

        Dictionary<(int AssetId, int NationalityPlayerId), PlayerPopulationRation> storedByGroup = await context.PlayerPopulationRations
            .Where(row => row.PlayerId == request.PlayerId)
            .ToDictionaryAsync(row => (row.AssetId, row.NationalityPlayerId), cancelToken);

        foreach (SavePopulationRationDto dto in request.Edicts.Populations)
        {
            if (storedByGroup.TryGetValue((dto.AssetId, dto.NationalityPlayerId), out PlayerPopulationRation? stored))
            {
                stored.Ration = dto.Ration;

                continue;
            }

            context.PlayerPopulationRations.Add(new PlayerPopulationRation
            {
                PlayerId = request.PlayerId,
                AssetId = dto.AssetId,
                NationalityPlayerId = dto.NationalityPlayerId,
                Ration = dto.Ration
            });
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Saved the edicts of Player Id {PlayerId}, with {RationCount} population ration(s).", request.PlayerId, request.Edicts.Populations.Count);

        return ServiceResultBase.SuccessNoContent();
    }

    private static async Task<List<string>> ValidateAsync(AscendantEmpireContext context, SaveEdictsRequest request, CancellationToken cancelToken)
    {
        var errors = new List<string>();

        if (Enum.IsDefined(request.Edicts.ForceRation) == false)
        {
            errors.Add($"{(int)request.Edicts.ForceRation} is not a ration.");
        }

        foreach (var duplicate in request.Edicts.Populations.GroupBy(row => (row.AssetId, row.NationalityPlayerId)).Where(group => group.Count() > 1))
        {
            errors.Add($"Asset {duplicate.Key.AssetId} of Player {duplicate.Key.NationalityPlayerId} is named more than once.");
        }

        if (request.Edicts.Populations.Count == 0)
        {
            return errors;
        }

        int[] assetIds = [.. request.Edicts.Populations.Select(row => row.AssetId).Distinct()];
        int[] nationalityIds = [.. request.Edicts.Populations.Select(row => row.NationalityPlayerId).Distinct()];

        Dictionary<int, string> codeByAssetId = await context.Assets
            .Where(asset => assetIds.Contains(asset.Id))
            .ToDictionaryAsync(asset => asset.Id, asset => asset.Code, cancelToken);

        int gameId = await context.Players
            .Where(player => player.Id == request.PlayerId)
            .Select(player => player.GameId)
            .SingleAsync(cancelToken);

        HashSet<int> playersInGame = [.. await context.Players
            .Where(player => player.GameId == gameId && nationalityIds.Contains(player.Id))
            .Select(player => player.Id)
            .ToListAsync(cancelToken)];

        foreach (SavePopulationRationDto row in request.Edicts.Populations)
        {
            if (Enum.IsDefined(row.Ration) == false)
            {
                errors.Add($"{(int)row.Ration} is not a ration.");
            }

            string? code = codeByAssetId.GetValueOrDefault(row.AssetId);

            if (code == PopulationAssetCodes.CIVILIANS)
            {
                if (row.NationalityPlayerId != request.PlayerId)
                {
                    errors.Add("Civilians are the player's own people, so their ration must name the player's own nationality.");
                }

                continue;
            }

            if (code is null || PopulationAssetCodes.SUBJUGATED.Contains(code) == false)
            {
                errors.Add($"Asset {row.AssetId} is not a status people are held under.");

                continue;
            }

            if (row.NationalityPlayerId == request.PlayerId)
            {
                errors.Add("Nobody can subjugate their own people, so a subjugated ration must name another nationality.");
            }
            else if (playersInGame.Contains(row.NationalityPlayerId) == false)
            {
                errors.Add($"Player {row.NationalityPlayerId} is not a player in this game.");
            }
        }

        return errors;
    }
}
