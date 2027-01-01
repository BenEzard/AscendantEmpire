using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Turns;
using AscendantEmpire.Domain.Enums.Turns;

namespace AscendantEmpire.Tests.Features.Maps.MapResources;

/// <summary>
/// Puts a Game on a Round and makes Assets obsolete for a Player.
/// </summary>
internal static class ObsoleteAssetTestData
{
    public const int CURRENT_ROUND = 5;

    public static async Task AddAsync(AscendantEmpireContext context, int gameId, int playerId, IEnumerable<int> assetIds, int obsoleteOnRound = CURRENT_ROUND)
    {
        context.TurnQueues.Add(new TurnQueue { GameId = gameId, QueueType = TurnQueueType.Campaign, CurrentRoundNumber = CURRENT_ROUND });

        context.PlayerUnlockedAssets.AddRange(assetIds.Select(assetId => new PlayerUnlockedAsset
        {
            PlayerId = playerId,
            AssetId = assetId,
            UnlockedOnRound = 1,
            ObsoleteOnRound = obsoleteOnRound
        }));

        await context.SaveChangesAsync();
    }
}
