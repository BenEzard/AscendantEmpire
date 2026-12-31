using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Technologies.Services;
using AscendantEmpire.Application.Helpers.ScaledNumerics;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Technologies;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;
using AscendantEmpire.Domain.Enums.Technologies;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Features.Technologies;

/// <summary>
/// Tests for <see cref="PlayerTechnologyYieldModifierService"/>: that a Player holds exactly the yield modifiers their discovered technologies grant.
/// </summary>
/// <remarks>
/// <para>
/// On the in-memory tier. The service is LINQ reads and tracked writes, with no raw SQL, bulk update or transaction.
/// </para>
/// <para>
/// It never saves, so every helper here commits on the service's behalf, the way a real caller does at the end of its own unit of work.
/// </para>
/// </remarks>
[TestFixture]
internal class PlayerTechnologyYieldModifierServiceTests : InMemoryTestBase
{
    private const int _GAME_ID = 1;
    private const int _MAP_RESOURCE_TYPE_ID = 5;

    private readonly PlayerTechnologyYieldModifierService _service =
        new(NullLogger<PlayerTechnologyYieldModifierService>.Instance);

    private int _playerId;
    private int _otherPlayerId;

    [SetUp]
    public async Task SeedPlayersAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = BuildPlayer("Tester");
        Player otherPlayer = BuildPlayer("Rival");

        context.Players.AddRange(player, otherPlayer);

        await context.SaveChangesAsync();

        _playerId = player.Id;
        _otherPlayerId = otherPlayer.Id;
    }

    #region Granting

    [Test, Description("A discovered technology's grants each become one modifier row sourced to that technology, which is the whole point of the reconcile.")]
    public async Task ShouldAddRowsWhenTechnologyIsDiscovered()
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await AddGrantAsync(technologyId, TileResource.Forage, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        int changed = await ReconcilePlayerAsync();

        List<PlayerYieldModifier> modifiers = await ListModifiersAsync(_playerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.EqualTo(2));
            Assert.That(modifiers, Has.Count.EqualTo(2));
            Assert.That(modifiers.Select(modifier => modifier.SourceType), Is.All.EqualTo(ModifierSourceType.Technology));
            Assert.That(modifiers.Select(modifier => modifier.SourceId), Is.All.EqualTo(technologyId));
            Assert.That(modifiers.Select(modifier => modifier.GameId), Is.All.EqualTo(_GAME_ID));
            Assert.That(
                modifiers.Select(modifier => modifier.Resource),
                Is.EquivalentTo(new[] { TileResource.Hunt, TileResource.Forage }));
            Assert.That(modifiers.Select(modifier => modifier.PercentValue), Is.All.EqualTo(200));
        }
    }

    [Test, Description("A bonus to a MapResource's harvest follows its technology: a row per discovered technology, repriced with the grant, and gone when the technology is lost.")]
    public async Task ShouldKeepMapResourceYieldBonusesInStepWithDiscoveredTechnologies()
    {
        int firstId = await AddTechnologyAsync("Stone.ThrowingStick");
        int secondId = await AddTechnologyAsync("Stone.Tracking");
        int undiscoveredId = await AddTechnologyAsync("Stone.Falconry");
        await AddMapResourceYieldGrantAsync(firstId, maximumBonus: 100);
        await AddMapResourceYieldGrantAsync(secondId, maximumBonus: 50);
        await AddMapResourceYieldGrantAsync(undiscoveredId, maximumBonus: 400);
        await SetStatusAsync(_playerId, firstId, TechnologyStatus.Discovered);
        await SetStatusAsync(_playerId, secondId, TechnologyStatus.Discovered);
        await SetStatusAsync(_playerId, undiscoveredId, TechnologyStatus.Available);

        int added = await ReconcilePlayerAsync();
        (int, long)[] afterAdding = await ListMapResourceYieldBonusesAsync();
        int unchanged = await ReconcilePlayerAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            (await context.TechnologyMapResourceYieldGrants.SingleAsync(grant => grant.TechnologyId == firstId)).MaximumBonus = 120;
            await context.SaveChangesAsync();
        }

        await ChangeStatusAsync(_playerId, secondId, TechnologyStatus.Available);
        await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That((added, unchanged), Is.EqualTo((2, 0)));
            Assert.That(afterAdding, Is.EquivalentTo(new[] { (firstId, 100L), (secondId, 50L) }));
            Assert.That(await ListMapResourceYieldBonusesAsync(), Is.EqualTo(new[] { (firstId, 120L) }));
        }
    }

    [Test, Description("MapResource modifiers from another source, or to another figure than the yield bonus, are somebody else's and survive the reconcile.")]
    public async Task ShouldLeaveOtherMapResourceModifiersAlone()
    {
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            context.PlayerMapResourceModifiers.AddRange(
                BuildMapResourceModifier(ModifierSourceType.Specialist, MapResourceModifierTarget.MaximumYieldBonus),
                BuildMapResourceModifier(ModifierSourceType.Technology, MapResourceModifierTarget.GrowthPercentage));
            await context.SaveChangesAsync();
        }

        int changed = await ReconcilePlayerAsync();

        await using AscendantEmpireContext readContext = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.Zero);
            Assert.That(await readContext.PlayerMapResourceModifiers.CountAsync(), Is.EqualTo(2));
        }
    }

    [Test, Description("A penalty grant copies through with its sign intact, since the floors belong to the value calculator rather than to storage.")]
    public async Task ShouldCopyNegativeValuesWhenGrantIsAPenalty()
    {
        int technologyId = await AddTechnologyAsync("Stone.Overhunting");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, flatWhole: -5, percentWhole: -20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerYieldModifier modifier = (await ListModifiersAsync(_playerId)).Single();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(modifier.FlatValue, Is.EqualTo(-5_000));
            Assert.That(modifier.PercentValue, Is.EqualTo(-200));
        }
    }

    [Test, Description("A grant with no biome becomes one all-biome row rather than one row per biome, which is what keeps an empire-wide bonus a single row.")]
    public async Task ShouldAddRowForEveryBiomeWhenGrantHasNullBiome()
    {
        int technologyId = await AddTechnologyAsync("Stone.Foraging");
        await AddGrantAsync(technologyId, TileResource.Forage, biome: null, flatWhole: 5);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        PlayerYieldModifier modifier = (await ListModifiersAsync(_playerId)).Single();

        Assert.That(modifier.BiomeTypeId, Is.Null);
    }

    [Test, Description("Two technologies granting the same resource and biome give two rows, because each source's contribution has to be losable on its own.")]
    public async Task ShouldAddRowsFromBothWhenTwoTechnologiesGrantSameResourceAndBiome()
    {
        int firstId = await AddTechnologyAsync("Stone.Hunting");
        int secondId = await AddTechnologyAsync("Stone.Tracking");
        await AddGrantAsync(firstId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await AddGrantAsync(secondId, TileResource.Hunt, BiomeType.Arid, percentWhole: 10);
        await SetStatusAsync(_playerId, firstId, TechnologyStatus.Discovered);
        await SetStatusAsync(_playerId, secondId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        List<PlayerYieldModifier> modifiers = await ListModifiersAsync(_playerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(modifiers, Has.Count.EqualTo(2));
            Assert.That(modifiers.Select(modifier => modifier.SourceId), Is.EquivalentTo(new[] { firstId, secondId }));
        }
    }

    [Test, Description("A material grant reconciles to a material row the same way a food grant does, since one mechanism now covers every tile resource.")]
    public async Task ShouldAddMaterialRowsWhenTechnologyGrantsMaterialYield()
    {
        int technologyId = await AddTechnologyAsync("Stone.MaterialYield");
        await AddGrantAsync(technologyId, TileResource.Wood, biome: null, percentWhole: 900);
        await AddGrantAsync(technologyId, TileResource.Stone, biome: null, percentWhole: 900);
        await AddGrantAsync(technologyId, TileResource.Bone, biome: null, percentWhole: 900);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        int changed = await ReconcilePlayerAsync();

        List<PlayerYieldModifier> modifiers = await ListModifiersAsync(_playerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.EqualTo(3));
            Assert.That(modifiers.Select(modifier => modifier.Resource), Is.EquivalentTo(new[] { TileResource.Wood, TileResource.Stone, TileResource.Bone }));
            Assert.That(modifiers.Select(modifier => modifier.PercentValue), Is.All.EqualTo(ScaledPercent.FromWholePercent(900).RawValue));
        }
    }

    #endregion

    #region Convergence

    [Test, Description("Losing a material-granting technology removes its material rows, so a Settlement's material harvest falls back to the base yield.")]
    public async Task ShouldRemoveMaterialRowsWhenTechnologyIsLost()
    {
        int technologyId = await AddTechnologyAsync("Stone.MaterialYield");
        await AddGrantAsync(technologyId, TileResource.Stone, biome: null, percentWhole: 900);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        await ChangeStatusAsync(_playerId, technologyId, TechnologyStatus.Available);

        int changed = await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(await ListModifiersAsync(_playerId), Is.Empty);
        }
    }

    [Test, Description("A second reconcile over unchanged state changes nothing, which is what makes the service safe to call on every discovery and every turn.")]
    public async Task ShouldChangeNothingWhenRunTwice()
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        int changed = await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.Zero);
            Assert.That(await ListModifiersAsync(_playerId), Has.Count.EqualTo(1));
        }
    }

    [Test, Description("Re-pricing a grant corrects the Player's existing row, which is the reason this converges rather than firing once on discovery.")]
    public async Task ShouldUpdateValuesWhenGrantIsRepriced()
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        await RepriceGrantAsync(technologyId, TileResource.Hunt, percentWhole: 35);

        int changed = await ReconcilePlayerAsync();

        List<PlayerYieldModifier> modifiers = await ListModifiersAsync(_playerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(modifiers, Has.Count.EqualTo(1), "the row is corrected rather than duplicated");
            Assert.That(modifiers.Single().PercentValue, Is.EqualTo(350));
        }
    }

    [Test, Description("Withdrawing a grant from the catalogue takes the Player's row with it, so a designer's edit cannot leave a bonus nothing grants.")]
    public async Task ShouldRemoveRowWhenGrantIsWithdrawnFromCatalogue()
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        await RemoveGrantsAsync(technologyId);

        int changed = await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(await ListModifiersAsync(_playerId), Is.Empty);
        }
    }

    [Test, Description("A modifier whose technology has left the catalogue is removed, since the catalogue is the authority on what a Player can hold.")]
    public async Task ShouldRemoveRowWhenTechnologyLeavesCatalogue()
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);

        await ReconcilePlayerAsync();

        await RemoveTechnologyAsync(technologyId);

        int changed = await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(await ListModifiersAsync(_playerId), Is.Empty);
        }
    }

    #endregion

    #region Scope

    [Test, Description("An Unlocked technology grants nothing: the acquisition cost is paid but the research is not done.")]
    public async Task ShouldAddNothingWhenTechnologyIsOnlyUnlocked()
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Unlocked);

        int changed = await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.Zero);
            Assert.That(await ListModifiersAsync(_playerId), Is.Empty);
        }
    }

    [TestCase(TechnologyStatus.Locked, Description = "A Locked technology grants nothing.")]
    [TestCase(TechnologyStatus.Available, Description = "An Available technology grants nothing.")]
    public async Task ShouldAddNothingWhenTechnologyIsNotDiscovered(TechnologyStatus status)
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, status);

        int changed = await ReconcilePlayerAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.Zero);
            Assert.That(await ListModifiersAsync(_playerId), Is.Empty);
        }
    }

    [Test, Description("Modifiers from a Specialist or a Department survive a reconcile that wants none, because this service owns only the Technology source.")]
    public async Task ShouldLeaveRowsAloneWhenSourceIsSpecialistOrDepartment()
    {
        await AddModifierAsync(ModifierSourceType.Specialist, sourceId: 77);
        await AddModifierAsync(ModifierSourceType.Department, sourceId: 88);

        int changed = await ReconcilePlayerAsync();

        List<PlayerYieldModifier> modifiers = await ListModifiersAsync(_playerId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.Zero);
            Assert.That(
                modifiers.Select(modifier => modifier.SourceType),
                Is.EquivalentTo(new[] { ModifierSourceType.Specialist, ModifierSourceType.Department }));
        }
    }

    [Test, Description("Reconciling a Game touches every Player in it, so a catalogue change does not need a per-Player call to reach them all.")]
    public async Task ShouldReconcileEveryPlayerWhenGameIsReconciled()
    {
        int technologyId = await AddTechnologyAsync("Stone.BiomeSkill.Arid");
        await AddGrantAsync(technologyId, TileResource.Hunt, BiomeType.Arid, percentWhole: 20);
        await SetStatusAsync(_playerId, technologyId, TechnologyStatus.Discovered);
        await SetStatusAsync(_otherPlayerId, technologyId, TechnologyStatus.Available);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        int changed = await _service.ReconcileGameAsync(context, _GAME_ID, CancellationToken.None);
        await context.SaveChangesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(await ListModifiersAsync(_playerId), Has.Count.EqualTo(1));
            Assert.That(await ListModifiersAsync(_otherPlayerId), Is.Empty);
        }
    }

    #endregion

    #region Helpers

    private static Player BuildPlayer(string rulerName)
    {
        return new Player
        {
            GameId = _GAME_ID,
            RulerTitle = Player.DEFAULT_RULER_TITLE,
            RulerName = rulerName,
            FactionName = $"{rulerName}s",
            PeopleName = $"{rulerName} People",
            Demonym = $"{rulerName}ian",
            Language = $"{rulerName}ish",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active
        };
    }

    private async Task<int> AddTechnologyAsync(string code)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var technology = new Technology
        {
            Code = code,
            DisplayName = code,
            IconPath = string.Empty,
            Era = TechnologyEra.Stone,
            SortOrder = await context.Technologies.CountAsync() + 1,
            DirectedRequired = 100
        };

        context.Technologies.Add(technology);
        await context.SaveChangesAsync();

        return technology.Id;
    }

    private async Task AddGrantAsync(
        int technologyId,
        TileResource resource,
        BiomeType? biome,
        int flatWhole = 0,
        int percentWhole = 0)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyYieldModifierGrants.Add(new TechnologyYieldModifierGrant
        {
            TechnologyId = technologyId,
            Resource = resource,
            BiomeTypeId = biome,
            FlatValue = ScaledAmount.FromWhole(flatWhole).RawValue,
            PercentValue = ScaledPercent.FromWholePercent(percentWhole).RawValue
        });

        await context.SaveChangesAsync();
    }

    private async Task AddMapResourceYieldGrantAsync(int technologyId, long maximumBonus)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyMapResourceYieldGrants.Add(new TechnologyMapResourceYieldGrant { TechnologyId = technologyId, MapResourceTypeId = _MAP_RESOURCE_TYPE_ID, MaximumBonus = maximumBonus });
        await context.SaveChangesAsync();
    }

    private PlayerMapResourceModifier BuildMapResourceModifier(ModifierSourceType sourceType, MapResourceModifierTarget target)
    {
        return new PlayerMapResourceModifier
        {
            GameId = _GAME_ID,
            PlayerId = _playerId,
            SourceType = sourceType,
            SourceId = 77,
            MapResourceTypeId = _MAP_RESOURCE_TYPE_ID,
            Target = target,
            FlatValue = 100
        };
    }

    private async Task<(int TechnologyId, long MaximumBonus)[]> ListMapResourceYieldBonusesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerMapResourceModifier[] modifiers = await context.PlayerMapResourceModifiers
            .Where(modifier => modifier.PlayerId == _playerId && modifier.Target == MapResourceModifierTarget.MaximumYieldBonus)
            .ToArrayAsync();

        return [.. modifiers.Select(modifier => (modifier.SourceId, modifier.FlatValue))];
    }

    private async Task RepriceGrantAsync(int technologyId, TileResource resource, int percentWhole)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        TechnologyYieldModifierGrant grant = await context.TechnologyYieldModifierGrants
            .SingleAsync(row => row.TechnologyId == technologyId && row.Resource == resource);

        grant.PercentValue = ScaledPercent.FromWholePercent(percentWhole).RawValue;

        await context.SaveChangesAsync();
    }

    private async Task RemoveGrantsAsync(int technologyId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.TechnologyYieldModifierGrants.RemoveRange(
            context.TechnologyYieldModifierGrants.Where(row => row.TechnologyId == technologyId));

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Deletes a technology and its grants, standing in for a designer dropping it from the catalogue.
    /// </summary>
    private async Task RemoveTechnologyAsync(int technologyId)
    {
        await RemoveGrantsAsync(technologyId);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.Technologies.RemoveRange(context.Technologies.Where(technology => technology.Id == technologyId));

        await context.SaveChangesAsync();
    }

    private async Task SetStatusAsync(int playerId, int technologyId, TechnologyStatus status)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerTechnologies.Add(new PlayerTechnology
        {
            PlayerId = playerId,
            TechnologyId = technologyId,
            GameId = _GAME_ID,
            Status = status,
            DirectedRequired = 100,
            DirectedPoints = 0,
            ExperiencePoints = 0,
            DiffusionPoints = 0
        });

        await context.SaveChangesAsync();
    }

    private async Task ChangeStatusAsync(int playerId, int technologyId, TechnologyStatus status)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        PlayerTechnology playerTechnology = await context.PlayerTechnologies.SingleAsync(row => row.PlayerId == playerId && row.TechnologyId == technologyId);
        playerTechnology.Status = status;

        await context.SaveChangesAsync();
    }

    private async Task AddModifierAsync(ModifierSourceType sourceType, int sourceId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.PlayerYieldModifiers.Add(new PlayerYieldModifier
        {
            GameId = _GAME_ID,
            PlayerId = _playerId,
            SourceType = sourceType,
            SourceId = sourceId,
            Resource = TileResource.Hunt,
            BiomeTypeId = BiomeType.Arid,
            FlatValue = 0,
            PercentValue = 200
        });

        await context.SaveChangesAsync();
    }

    /// <summary>
    /// Reconciles the Player and commits, since the service joins its caller's unit of work and never saves.
    /// </summary>
    private async Task<int> ReconcilePlayerAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        int changed = await _service.ReconcileAsync(context, _GAME_ID, _playerId, CancellationToken.None);

        await context.SaveChangesAsync();

        return changed;
    }

    private async Task<List<PlayerYieldModifier>> ListModifiersAsync(int playerId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.PlayerYieldModifiers
            .AsNoTracking()
            .Where(modifier => modifier.PlayerId == playerId)
            .ToListAsync();
    }

    #endregion
}
