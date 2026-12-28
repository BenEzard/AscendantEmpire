using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Maps.BattleMaps;
using AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;
using AscendantEmpire.BackendContracts.MapGallery.GetBattleMapPreviewVision;
using AscendantEmpire.Domain.Enums.Maps;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.Features.Maps.BattleMaps;

/// <summary>
/// Tests for the Map Editor's line of sight check on a previewed Battle Map.
/// </summary>
[TestFixture]
internal class GetBattleMapPreviewVisionHandlerTests
{
    private const int _SIZE = TestGameSettings.MINIMUM_BATTLE_MAP_SIZE;

    private static readonly GetBattleMapPreviewVisionRequest _request = new(CampaignMapGalleryIndexId: 7, X: 1, Y: 2, Seed: 11, Size: _SIZE, BattleX: 8, BattleY: 9, Sight: 1);

    [Test, Description("The previewed map's own heights decide what is seen, by the same rules as a Unit in a game.")]
    public async Task ShouldSeeByTheHeightsOfThePreviewedMapAsync()
    {
        const int viewer = (9 * _SIZE) + 8;
        int[] altitudes = [.. Enumerable.Range(0, _SIZE * _SIZE).Select(position => position == viewer ? 2 : position % 7 == 0 ? 3 : 0)];
        int range = BattleFieldOfView.GetRange(sightRaw: 1_000, TestGameSettings.BATTLEFIELD_SIGHT_MULTIPLIER, altitude: 2);

        ServiceResult<BattleMapPreviewVision> result = await CheckAsync(_request, Preview(altitudes));

        BattleSight sight = BattleFieldOfView.GetSight(new BattleSightGrid(_SIZE, altitudes, new bool[_SIZE * _SIZE]), viewer, range);

        Assert.That(result.HasSucceeded, Is.True, () => string.Join("; ", result.Errors));
        Assert.That(sight.Watched, Is.Not.EqualTo(sight.Explored), "The two have to differ to prove which one is sent.");
        Assert.That(result.SuccessValue!.SeenTiles.Select(tile => (tile.Y * _SIZE) + tile.X), Is.EqualTo(sight.Watched));
    }

    [TestCase(-1, 0, 1, Description = "A battle tile left of the map is refused.")]
    [TestCase(_SIZE, 0, 1, Description = "A battle tile past the right edge is refused, rather than read as one on the next row.")]
    [TestCase(0, _SIZE, 1, Description = "A battle tile below the map is refused.")]
    [TestCase(0, 0, -1, Description = "Sight cannot be negative.")]
    [TestCase(0, 0, 1_001, Description = "Sight has a ceiling, well short of overflowing.")]
    public async Task ShouldRefuseBadInputAsync(int battleX, int battleY, int sight)
    {
        ServiceResult<BattleMapPreviewVision> result = await CheckAsync(_request with { BattleX = battleX, BattleY = battleY, Sight = sight }, Preview(new int[_SIZE * _SIZE]));

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.GenericError));
    }

    [Test, Description("A map that cannot be found stays a 404, rather than turning into a bad request.")]
    public async Task ShouldReportAMissingMapAsNotFoundAsync()
    {
        ServiceResult<BattleMapPreviewVision> result = await CheckAsync(_request, ServiceResult<DTBattleMapPreview>.NotFound("Campaign Map not found."));

        Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
    }

    private static ServiceResult<DTBattleMapPreview> Preview(IReadOnlyList<int> altitudes)
    {
        DTBattleMapPreviewTile[] tiles =
        [
            .. altitudes.Select((altitude, position) => new DTBattleMapPreviewTile(
                X: position % _SIZE,
                Y: position / _SIZE,
                AltitudeLevel: altitude,
                BiomeTypeId: BiomeType.Grassland,
                BattleMapBiomeTypeId: BattleMapBiomeType.Grassland))
        ];

        return ServiceResult<DTBattleMapPreview>.Succeed(new DTBattleMapPreview(_SIZE, "11", tiles));
    }

    private static async Task<ServiceResult<BattleMapPreviewVision>> CheckAsync(GetBattleMapPreviewVisionRequest request, ServiceResult<DTBattleMapPreview> preview)
    {
        IMediator mediator = Substitute.For<IMediator>();
        mediator.Send(new GetBattleMapPreviewRequest(CampaignMapGalleryIndexId: 7, X: 1, Y: 2, Seed: 11, Size: _SIZE), Arg.Any<CancellationToken>()).Returns(preview);

        GetBattleMapPreviewVisionHandler handler = new(mediator, TestGameSettings.Create());

        return await handler.Handle(request, CancellationToken.None);
    }
}
