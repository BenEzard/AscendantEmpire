using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.UnitComponents.Handlers;
using AscendantEmpire.BackendContracts.UnitDesigns.GetCompiledUnitTemplate;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests.UnitDesigns.Designer;

/// <summary>
/// Integration tests for compiling a template into its denormalized snapshot, and reading that snapshot
/// back without the unlock filter (the case that makes enemy-design analysis possible).
/// </summary>
internal class CompileUnitTemplateHandlerTests : SqlServerTestBase
{
    private int _templateId;
    private int _equipmentComponentId;

    /// <summary>
    /// Seeds a global template: a body (with crush + an "amphibious" tag and three slots) fitted with a
    /// weapon, an armour and an equipment carrying a "settler" capability tag. No player unlocks are
    /// seeded — the compiled read must work without them.
    /// </summary>
    private async Task SeedAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var amphibious = new Tag { Code = "amphibious", DisplayName = "Amphibious", TagType = TagType.Ability };
        var settler = new Tag { Code = "settler", DisplayName = "Settler", TagType = TagType.Combat };

        var body = new UnitComponent
        {
            Code = "test_body",
            DisplayName = "Test Body",
            ComponentType = ComponentType.Body,
            Weight = 100,
            // Deliberately different from Detection: the campaign map reads sight, so equal values would let a
            // handler read the wrong column and still pass.
            Sight = 2000,
            Detection = 1000,
            Visibility = 2000,
            CarryingCapacity = 3000,
            Tags = [new UnitComponentTag { Tag = amphibious }],
            Body = new UnitComponentBody
            {
                MovementDomain = DomainType.Land,
                MovementClass = MovementClass.Mounted,
                // Raw fixed-point (Scale 1,000): 3,000 = 3.0 campaign, 6,000 = 6.0 battlefield movement points.
                // The compile step unscales these into the snapshot's decimals (asserted as 3m below).
                CampaignMovementPoints = 3000,
                // Authored battlefield movement is deliberately left at a value the compile step must NOT use: since UD-52 the snapshot derives
                // battle-map movement from Power minus carried weight instead (7.0 - 0.045 = 6.955, asserted below).
                BattlefieldMovementPoints = 6000,
                Power = 7000,
            },
            // A body may carry its own inherent weapon (here a crush attack), which the compiler folds in.
            Weapon = new UnitComponentWeapon
            {
                Attack = new DamageProfile { Crush = 200 },
                MinimumRange = 0,
                MaximumRange = 1,
            },
            // Only bodies expose slots, so they live on the body extension.
        };
        body.Body!.Slots =
        [
            new UnitComponentSlot { Code = "weapon-1", DisplayName = "Weapon", IsVisible = true, UIXPosition = 0, UIYPosition = 0 },
            new UnitComponentSlot { Code = "armour-1", DisplayName = "Armour", IsVisible = true, UIXPosition = 1, UIYPosition = 0 },
            new UnitComponentSlot { Code = "utility-1", DisplayName = "Utility", IsVisible = true, UIXPosition = 2, UIYPosition = 0 },
        ];

        var weapon = new UnitComponent
        {
            Code = "wpn",
            DisplayName = "Test Weapon",
            ComponentType = ComponentType.Weapon,
            Weight = 10,
            Sight = 250,
            Detection = 500,
            Visibility = 700,
            CarryingCapacity = 1000,
            Weapon = new UnitComponentWeapon
            {
                Attack = new DamageProfile { Slash = 1000, Pierce = 500, Crush = 50 },
                MinimumRange = 1,
                MaximumRange = 4,
            },
        };

        var armour = new UnitComponent
        {
            Code = "arm",
            DisplayName = "Test Armour",
            ComponentType = ComponentType.Armour,
            Weight = 30,
            CarryingCapacity = 500,
            Armour = new UnitComponentArmour { Resistance = new DamageProfile { Slash = 100, Pierce = 250 } },
        };

        var equipment = new UnitComponent
        {
            Code = "camping_goods",
            DisplayName = "Camping Goods",
            ComponentType = ComponentType.Equipment,
            Weight = 5,
            Tags = [new UnitComponentTag { Tag = settler }],
        };

        context.UnitComponents.AddRange(body, weapon, armour, equipment);
        await context.SaveChangesAsync();

        List<UnitComponentSlot> slots = [.. body.Body!.Slots.OrderBy(s => s.UIXPosition)];

        var template = new UnitTemplate
        {
            Code = "tmpl_global",
            DisplayName = "Global Template",
            MapImagePath = "global.png",
            BodyComponentId = body.Id,
            Components =
            [
                new UnitTemplateComponent { UnitComponentSlotId = slots[0].Id, UnitComponentId = weapon.Id },
                new UnitTemplateComponent { UnitComponentSlotId = slots[1].Id, UnitComponentId = armour.Id },
                new UnitTemplateComponent { UnitComponentSlotId = slots[2].Id, UnitComponentId = equipment.Id },
            ],
        };
        context.UnitTemplates.Add(template);
        await context.SaveChangesAsync();

        _templateId = template.Id;
        _equipmentComponentId = equipment.Id;
    }

    private async Task<ServiceResult<int>> CompileAsync(int compiledOnTurn)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        var handler = new CompileUnitTemplateHandler(new NullLogger<CompileUnitTemplateHandler>(), context);
        return await handler.Handle(new CompileUnitTemplateRequest(_templateId, compiledOnTurn), CancellationToken.None);
    }

    private async Task<ServiceResult<CompiledUnitTemplateView>> ReadCompiledAsync(int gameId)
    {
        var handler = new GetCompiledUnitTemplateHandler(DbFactory);
        return await handler.Handle(new GetCompiledUnitTemplateRequest(gameId, _templateId), CancellationToken.None);
    }

    /// <summary>
    /// Turns the seeded global template into a custom one owned by a Player in a new Game, and returns that Game's id.
    /// </summary>
    private async Task<int> AssignTemplateToNewGameAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        var game = new GameIndex
        {
            GameName = "Test Game",
            CampaignMapIndexId = 0,
            NumberOfPlayers = 1,
            CreationStatus = GameCreationStatus.SetupInProgress,
            PlayStatus = GamePlayStatus.SetupInProgress,
            CreatedAt = DateTimeOffset.UtcNow,
            GenerationSeed = 0,
            BattleMapSize = 50,
        };
        context.GameIndex.Add(game);
        await context.SaveChangesAsync();

        var player = new Player
        {
            GameId = game.Id,
            UserId = null,
            RulerTitle = "King",
            RulerName = "Tester",
            FactionName = "Testers",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png",
            Status = PlayerStatus.Active,
        };
        context.Players.Add(player);
        await context.SaveChangesAsync();

        UnitTemplate template = await context.UnitTemplates.SingleAsync(t => t.Id == _templateId);
        template.Code = null;
        template.GameId = game.Id;
        template.PlayerId = player.Id;
        await context.SaveChangesAsync();

        return game.Id;
    }

    [Test, Description("Compiling aggregates body + fitted stats into typed columns, and captures resolved components and capabilities.")]
    public async Task CompileWritesAggregatedSnapshotAsync()
    {
        await SeedAsync();

        ServiceResult<int> result = await CompileAsync(compiledOnTurn: 5);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        CompiledUnitTemplate snapshot = await verify.CompiledUnitTemplates
            .Include(c => c.Components)
            .Include(c => c.Capabilities)
            .SingleAsync(c => c.UnitTemplateId == _templateId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));

            // Aggregates: weights/sight/detection/visibility summed across body + 3 fitted.
            Assert.That(snapshot.TotalWeight, Is.EqualTo(145), "100 + 10 + 30 + 5.");
            Assert.That(snapshot.TotalSight, Is.EqualTo(2250), "Body 2000 + weapon 250; the armour's and equipment's null Sight contribute nothing.");
            Assert.That(snapshot.TotalSight, Is.Not.EqualTo(snapshot.TotalDetection), "Sight is its own stat, not a copy of detection.");
            Assert.That(snapshot.TotalDetection, Is.EqualTo(1500), "1000 + 500.");
            Assert.That(snapshot.TotalVisibility, Is.EqualTo(2700), "2000 + 700.");

            // Attack = fitted weapon attack, with the body's own inherent weapon folded into Crush.
            Assert.That(snapshot.Attack.Slash, Is.EqualTo(1000));
            Assert.That(snapshot.Attack.Crush, Is.EqualTo(250), "Fitted weapon crush 50 + body's inherent weapon crush 200.");
            Assert.That(snapshot.Resistance.Pierce, Is.EqualTo(250), "From the fitted armour.");

            // Body-derived movement. Campaign movement is copied through as the raw fixed-point long (3,000 = 3.0).
            Assert.That(snapshot.MovementDomain, Is.EqualTo(DomainType.Land));
            Assert.That(snapshot.CampaignMovementPoints, Is.EqualTo(3000));
            Assert.That(snapshot.CompiledOnTurn, Is.EqualTo(5));

            // Battle-map movement is derived, not copied: power 7,000 minus the 45 of carried weight (10 + 30 + 5). The body's own weight of 100
            // does not count against it, and the 6,000 authored on the body is ignored entirely.
            Assert.That(snapshot.BattlefieldMovementPoints, Is.EqualTo(6955), "7,000 power - 45 carried; the body's own 100 weight is excluded.");
            Assert.That(snapshot.BattlefieldMovementPoints, Is.Not.EqualTo(6000), "The value authored on the body must not be copied through.");

            // Components: body (null slot) + 3 fitted.
            Assert.That(snapshot.Components, Has.Count.EqualTo(4));
            Assert.That(snapshot.Components.Count(c => c.UnitComponentSlotId == null), Is.EqualTo(1), "The body sits in no slot.");

            // Capabilities: the union of the body's and equipment's tags.
            Assert.That(snapshot.Capabilities.Select(c => c.TagCode), Is.EquivalentTo(new[] { "amphibious", "settler" }));
        }
    }

    [Test, Description("A tag on a fitted Training component reaches the compiled template, which is how Rock Climbing and Abseiling take effect.")]
    public async Task ShouldCompileTheTagOfAFittedTrainingComponentAsync()
    {
        await SeedAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            UnitTemplateComponent fitted = await context.UnitTemplates
                .Where(template => template.Id == _templateId)
                .SelectMany(template => template.Components)
                .SingleAsync(component => component.UnitComponentId == _equipmentComponentId);

            fitted.UnitComponent = new UnitComponent
            {
                Code = "abseiling",
                DisplayName = "Abseiling",
                ComponentType = ComponentType.Training,
                Weight = 0,
                Tags = [new UnitComponentTag { Tag = BuildMovementTag(CapabilityTagCodes.ABSEILER) }],
            };

            await context.SaveChangesAsync();
        }

        await CompileAsync(compiledOnTurn: 1);

        Assert.That(await ReadCapabilityCodesAsync(), Does.Contain(CapabilityTagCodes.ABSEILER));
    }

    [Test, Description("Drownable is worked out from the fitted weight alone, so a heavy body does not count, and it goes again once the load is light enough.")]
    public async Task ShouldCompileDrownableFromTheFittedWeightAsync()
    {
        await SeedAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            UnitComponent body = await context.UnitComponents.SingleAsync(component => component.Code == "test_body");
            body.Weight = 5000;
            body.Tags.Add(new UnitComponentTag { Tag = BuildMovementTag(CapabilityTagCodes.WATER_BORNE) });

            await context.SaveChangesAsync();
        }

        await SetArmourWeightAsync(2000);
        await CompileAsync(compiledOnTurn: 1);
        List<string> heavilyLoaded = await ReadCapabilityCodesAsync();

        await SetArmourWeightAsync(30);
        await CompileAsync(compiledOnTurn: 2);
        List<string> lightlyLoaded = await ReadCapabilityCodesAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(heavilyLoaded, Is.SupersetOf(new[] { CapabilityTagCodes.WATER_BORNE, CapabilityTagCodes.DROWNABLE }));
            Assert.That(lightlyLoaded, Does.Contain(CapabilityTagCodes.WATER_BORNE).And.Not.Contain(CapabilityTagCodes.DROWNABLE));
        }
    }

    [Test, Description("Only a design left out of the troop limit is refused for having an attack, whatever the damage type and wherever it comes from.")]
    public async Task ShouldRefuseAnAttackOnlyWhenTheTagIsLeftOutOfTheTroopLimitAsync([Values] bool countsTowardsCommandLimit, [Values] bool attackIsOnBody)
    {
        await SeedAsync();

        (string Name, DamageProfile Attack)[] cases =
        [
            ("None", new DamageProfile()),
            (nameof(DamageProfile.Slash), new DamageProfile { Slash = 1 }),
            (nameof(DamageProfile.Pierce), new DamageProfile { Pierce = 1 }),
            (nameof(DamageProfile.Crush), new DamageProfile { Crush = 1 }),
            (nameof(DamageProfile.Burn), new DamageProfile { Burn = 1 }),
            (nameof(DamageProfile.Poison), new DamageProfile { Poison = 1 }),
        ];

        using (Assert.EnterMultipleScope())
        {
            foreach ((string name, DamageProfile attack) in cases)
            {
                await SetTroopLimitAndAttackAsync(countsTowardsCommandLimit, bodyAttack: attackIsOnBody ? attack : new DamageProfile(), weaponAttack: attackIsOnBody ? new DamageProfile() : attack);

                ServiceResult<int> result = await CompileAsync(compiledOnTurn: 1);
                bool shouldCompile = countsTowardsCommandLimit || name == "None";

                Assert.That(result.HasSucceeded, Is.EqualTo(shouldCompile), name);

                if (shouldCompile == false)
                {
                    string error = string.Join("; ", result.Errors);
                    Assert.That(error, Does.Contain("Settler").And.Contain(attackIsOnBody ? "Test Body" : "Test Weapon"), name);
                    Assert.That(error, Does.Not.Contain(attackIsOnBody ? "Test Weapon" : "Test Body"), name);
                }
            }
        }
    }

    private async Task SetTroopLimitAndAttackAsync(bool countsTowardsCommandLimit, DamageProfile bodyAttack, DamageProfile weaponAttack)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Tag settler = await context.Tags.SingleAsync(tag => tag.Code == "settler");
        settler.TagType = TagType.MilitaryOrganisationalGroup;
        settler.LeadershipModel = LeadershipModel.Unled;
        settler.CountsTowardsCommandLimit = countsTowardsCommandLimit;

        List<UnitComponent> armedComponents = await context.UnitComponents
            .Include(component => component.Weapon)
            .Where(component => component.Weapon != null)
            .ToListAsync();

        foreach (UnitComponent component in armedComponents)
        {
            component.Weapon!.Attack = component.ComponentType == ComponentType.Body ? bodyAttack : weaponAttack;
        }

        await context.SaveChangesAsync();
    }

    private static Tag BuildMovementTag(string code)
    {
        return new Tag { Code = code, DisplayName = code, TagType = TagType.Movement };
    }

    private async Task SetArmourWeightAsync(long weight)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        UnitComponent armour = await context.UnitComponents.SingleAsync(component => component.Code == "arm");
        armour.Weight = weight;

        await context.SaveChangesAsync();
    }

    private async Task<List<string>> ReadCapabilityCodesAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.CompiledUnitTemplateCapabilities
            .Where(capability => capability.CompiledUnitTemplateId == _templateId)
            .Select(capability => capability.TagCode)
            .ToListAsync();
    }

    [Test, Description("A design's Carrying Capacity is its body's figure plus every fitted component's, so a pack-carrying component raises what the whole design can haul.")]
    public async Task ShouldSumCarryingCapacityAcrossBodyAndFittedComponentsAsync()
    {
        await SeedAsync();

        await CompileAsync(compiledOnTurn: 1);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        CompiledUnitTemplate snapshot = await verify.CompiledUnitTemplates.SingleAsync(c => c.UnitTemplateId == _templateId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshot.CarryingCapacity, Is.EqualTo(4500), "Body 3,000 + weapon 1,000 + armour 500; the equipment's null contributes nothing.");
            Assert.That(snapshot.CarryingCapacity, Is.Not.EqualTo(snapshot.TotalWeight), "Carrying Capacity is its own stat, not the design's mass.");
        }
    }

    [Test, Description("A fitted component with no Carrying Capacity contributes nothing and does not stop the others counting, which is the mixed design the catalogue will mostly hold.")]
    public async Task ShouldIgnoreNullCarryingCapacityWhenSummingContributorsAsync()
    {
        await SeedAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            UnitComponent armour = await context.UnitComponents.SingleAsync(component => component.Code == "arm");
            armour.CarryingCapacity = null;

            await context.SaveChangesAsync();
        }

        await CompileAsync(compiledOnTurn: 1);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        CompiledUnitTemplate snapshot = await verify.CompiledUnitTemplates.SingleAsync(c => c.UnitTemplateId == _templateId);

        Assert.That(snapshot.CarryingCapacity, Is.EqualTo(4000), "Body 3,000 + weapon 1,000; the armour's and equipment's nulls contribute nothing.");
    }

    [Test, Description("A design whose body carries nothing and whose components add nothing compiles to zero rather than to null, since every snapshot has a figure.")]
    public async Task ShouldCompileZeroWhenNothingContributesCarryingCapacityAsync()
    {
        await SeedAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            List<UnitComponent> components = await context.UnitComponents.ToListAsync();
            foreach (UnitComponent component in components)
            {
                component.CarryingCapacity = null;
            }

            await context.SaveChangesAsync();
        }

        await CompileAsync(compiledOnTurn: 1);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        CompiledUnitTemplate snapshot = await verify.CompiledUnitTemplates.SingleAsync(c => c.UnitTemplateId == _templateId);

        Assert.That(snapshot.CarryingCapacity, Is.Zero);
    }

    [Test, Description("A template whose components all carry a null Sight compiles to a TotalSight of zero, which the campaign map reads as blind.")]
    public async Task CompileWithNoSightValuesWritesZeroTotalSightAsync()
    {
        await SeedAsync();

        // Sight is nullable and has no default, so an un-authored catalogue is the normal state of every
        // component until someone sets a value in the Entity Setup Tool. Strip the seeded values to reproduce it.
        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            List<UnitComponent> components = await context.UnitComponents.ToListAsync();
            foreach (UnitComponent component in components)
            {
                component.Sight = null;
            }

            await context.SaveChangesAsync();
        }

        await CompileAsync(compiledOnTurn: 1);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        CompiledUnitTemplate snapshot = await verify.CompiledUnitTemplates.SingleAsync(c => c.UnitTemplateId == _templateId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshot.TotalSight, Is.Zero, "Null Sight contributes nothing, so the sum stays at zero rather than falling back to another stat.");
            Assert.That(snapshot.TotalDetection, Is.EqualTo(1500), "Detection is untouched by the absence of Sight.");
        }
    }

    [Test, Description("The compiled read returns the snapshot with NO unlock filter — even components no player has unlocked.")]
    public async Task CompiledReadIgnoresUnlocksAsync()
    {
        await SeedAsync();
        await CompileAsync(compiledOnTurn: 1);

        // No PlayerUnlockedComponent rows were ever seeded, yet the compiled read still returns everything.
        // The template is global, so any Game may read it.
        ServiceResult<CompiledUnitTemplateView> result = await ReadCompiledAsync(gameId: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));

            CompiledUnitTemplateView view = result.SuccessValue!;
            Assert.That(view.Components.Any(c => c.UnitComponentId == _equipmentComponentId), Is.True,
                "A component no player unlocked still appears in the compiled (enemy-viewable) snapshot.");
            Assert.That(view.Capabilities.Any(c => c.TagCode == "settler"), Is.True);
        }
    }

    [Test, Description("A custom design is readable from its own Game but not-found from any other, so stepping through ids cannot reveal designs from Games the caller is not in.")]
    public async Task CompiledReadHidesCustomTemplatesFromOtherGamesAsync()
    {
        await SeedAsync();
        await CompileAsync(compiledOnTurn: 1);
        int owningGameId = await AssignTemplateToNewGameAsync();

        ServiceResult<CompiledUnitTemplateView> fromOwningGame = await ReadCompiledAsync(owningGameId);
        ServiceResult<CompiledUnitTemplateView> fromOtherGame = await ReadCompiledAsync(owningGameId + 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(fromOwningGame.StatusCode, Is.EqualTo(ServiceResultStatus.Success));
            Assert.That(fromOtherGame.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
            Assert.That(fromOtherGame.SuccessValue, Is.Null);
        }
    }

    [Test, Description("The body's movement class is copied onto a new snapshot and refreshed on an existing one, so an edited body does not leave its templates moving the old way.")]
    public async Task CompileCopiesMovementClassFromBodyAsync()
    {
        await SeedAsync();
        await CompileAsync(compiledOnTurn: 1);

        MovementClass? firstCompile = await ReadSnapshotMovementClassAsync();

        await using (AscendantEmpireContext context = await DbFactory.CreateDbContextAsync())
        {
            UnitComponent body = await context.UnitComponents.Include(component => component.Body).SingleAsync(component => component.Code == "test_body");
            body.Body!.MovementClass = MovementClass.Wheeled;

            await context.SaveChangesAsync();
        }

        await CompileAsync(compiledOnTurn: 2);

        MovementClass? secondCompile = await ReadSnapshotMovementClassAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstCompile, Is.EqualTo(MovementClass.Mounted));
            Assert.That(secondCompile, Is.EqualTo(MovementClass.Wheeled));
        }
    }

    private async Task<MovementClass?> ReadSnapshotMovementClassAsync()
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        return await context.CompiledUnitTemplates
            .Where(compiled => compiled.UnitTemplateId == _templateId)
            .Select(compiled => compiled.MovementClass)
            .SingleAsync();
    }

    [Test, Description("Recompiling upserts in place — no duplicate snapshot rows or children.")]
    public async Task RecompileReplacesSnapshotWithoutDuplicatesAsync()
    {
        await SeedAsync();

        await CompileAsync(compiledOnTurn: 1);
        await CompileAsync(compiledOnTurn: 2);

        await using AscendantEmpireContext verify = await DbFactory.CreateDbContextAsync();
        int snapshotCount = await verify.CompiledUnitTemplates.CountAsync(c => c.UnitTemplateId == _templateId);
        CompiledUnitTemplate snapshot = await verify.CompiledUnitTemplates
            .Include(c => c.Components)
            .Include(c => c.Capabilities)
            .SingleAsync(c => c.UnitTemplateId == _templateId);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshotCount, Is.EqualTo(1), "Still one snapshot row.");
            Assert.That(snapshot.Components, Has.Count.EqualTo(4), "Children replaced, not appended.");
            Assert.That(snapshot.Capabilities, Has.Count.EqualTo(2));
            Assert.That(snapshot.CompiledOnTurn, Is.EqualTo(2), "Reflects the latest compile.");
        }
    }
}
