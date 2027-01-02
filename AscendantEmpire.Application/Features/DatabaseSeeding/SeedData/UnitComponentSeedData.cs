using AscendantEmpire.BackendContracts.UnitDesigns.BulkUpsertUnitComponents;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// The initial <c>unitdesigns.UnitComponent</c> catalogue values applied by the database seed.
/// </summary>
/// <remarks>
/// <para>
/// This is the second half of the starting requirements: the human body the starter templates build on, the equipment and training that give them their
/// organisation, and the primitive weapons the body's weapon slots expect. See <c>docs/design/starting-requirements.md</c>.
/// </para>
/// <para>
/// The tags these components carry are named by code only; their definitions live in <see cref="TagSeedData"/> and are written by the seed's tag step,
/// which the components step declares a dependency on. Keeping them in one place is what lets the tag catalogue be re-seeded without the components.
/// </para>
/// <para>
/// Every numeric stat uses the Scale 1,000 fixed-point convention — 1,000 raw means 1.0 — and is written raw here, because the component bulk-upsert takes raw
/// values and does no scaling of its own. That is the opposite of <see cref="BiomeSeedData"/>, whose handler scales on the way in.
/// </para>
/// <para>
/// Slots are matched by <c>Code</c> because their <c>Id</c> is left null, so re-running the seed updates the existing slot rows in place and the template
/// components fitted into them survive. Renaming a slot's code here would instead drop the old slot and everything fitted to it.
/// </para>
/// </remarks>
internal static class UnitComponentSeedData
{
    /// <summary>
    /// The standard human body, whose food requirement is also what a Settlement's people eat.
    /// </summary>
    public const string HUMAN_BODY_CODE = "human";

    /// <summary>
    /// What one human costs in food per turn — one unit of the <c>human-food</c> set, scaled.
    /// </summary>
    /// <remarks>
    /// A unit of the set rather than of an Asset, so what actually feeds the man depends on which of the set's Assets the tile holds; Berries cost more of
    /// themselves per unit than meat does. See <c>docs/design/units/unit-support-and-supply.md</c>.
    /// </remarks>
    private const long _HUMAN_FOOD_PER_INDIVIDUAL = 1_000;

    /// <summary>
    /// What one individual can carry, before any technology or additional component adds to it - three Turns' food, since a foodstuff weighs one.
    /// </summary>
    /// <remarks>
    /// Reachable outside the seed so the test catalogue can build its body from the shipped figure rather than restate it. The Starting Resources levels are
    /// priced against this number, and a fixture carrying its own copy would let a change here break game creation while the suite stayed green.
    /// </remarks>
    internal const long BASE_CARRYING_CAPACITY_PER_INDIVIDUAL = 3_000;

    /// <summary>
    /// Builds the component catalogue payload to seed.
    /// </summary>
    /// <remarks>
    /// No <c>Tags</c> list: the bulk-upsert resolves each component's TagCodes against the payload plus whatever is already in the database, and the seed's
    /// tag step has committed them by the time this runs.
    /// </remarks>
    public static BulkUpsertUnitComponentsDto Build()
    {
        return new BulkUpsertUnitComponentsDto
        {
            Components =
            [
                BuildHumanBody(),
                BuildCampingMaterials(),
                BuildScoutTraining(),
                BuildBasicRecon(),
                BuildRockClimbing(),
                BuildAbseiling(),
                BuildPrimitiveSpear(),
                BuildClub(),
                BuildThrowingStones(),
                BuildSling(),
                BuildBlowPipe(),
            ],
        };
    }

    /// <summary>
    /// The one body in the catalogue, and the base both starter templates are built on.
    /// </summary>
    /// <remarks>
    /// Carries <c>infantry</c> so an undressed human is a commissioned infantry unit; a fitted component's organisation tag overrides that, which is how the same
    /// body becomes a settler party or a lone scout.
    /// </remarks>
    private static UnitComponentDto BuildHumanBody()
    {
        return new UnitComponentDto
        {
            Code = HUMAN_BODY_CODE,
            DisplayName = "Human",
            Description = "A human with opposable thumbs, as impressive as they are.",
            ComponentType = ComponentType.Body,
            DesignerImagePath = "/unit-design/base/human-primitive_full-size.png",
            Weight = 1_000,
            Sight = 1_000,
            Detection = 1_000,
            CarryingCapacity = BASE_CARRYING_CAPACITY_PER_INDIVIDUAL,
            TagCodes = ["infantry", CapabilityTagCodes.CAN_LEARN_SWIMMING],

            // Stated here rather than left to the designer because the bulk upsert reconciles requirements to exactly the payload: a seed that named none
            // would delete the body's food need every time this target was re-run, and nothing would say so.
            SupplyRequirements =
            [
                new UnitComponentSupplyRequirementDto
                {
                    SupplySetCode = SupplySetSeedData.HUMAN_FOOD,
                    Quantity = _HUMAN_FOOD_PER_INDIVIDUAL,
                }
            ],
            Body = new UnitComponentBodyDto
            {
                MovementDomain = DomainType.Land,
                MovementClass = MovementClass.Foot,
                CampaignMovementPoints = 1_000,

                // Derived at compile time from the campaign allowance, so it is not authored here.
                BattlefieldMovementPoints = 0,
                Power = 7000,
                Hitpoints = 0,
                Slots = BuildHumanBodySlots(),
            },
        };
    }

    /// <summary>
    /// The seven slots the human body exposes, with the UI offsets the Unit Designer draws them at.
    /// </summary>
    /// <remarks>
    /// The two that matter to the starting requirements are <c>slot-6</c> (Equipment), which the settler fits its camping materials into, and <c>training-1</c>
    /// (Training), which the scout fits its recon training into. The gap at <c>slot-3</c> is historical and deliberate.
    /// </remarks>
    private static IReadOnlyCollection<UnitComponentSlotDto> BuildHumanBodySlots()
    {
        return
        [
            new UnitComponentSlotDto
            {
                Code = "slot-1",
                DisplayName = "Primary Weapon",
                IsVisible = true,
                UIXPosition = -0.6803m,
                UIYPosition = 0.2225m,
                Rules = [ComponentTypeIn("Armour,Weapon")],
            },
            new UnitComponentSlotDto
            {
                Code = "slot-2",
                DisplayName = "Secondary Weapon",
                IsVisible = true,
                UIXPosition = 0.9655m,
                UIYPosition = 0.2254m,
                Rules = [ComponentTypeIn("Armour")],
            },
            new UnitComponentSlotDto
            {
                Code = "slot-4",
                DisplayName = "Head",
                IsVisible = true,
                UIXPosition = -0.4241m,
                UIYPosition = -0.9549m,
                Rules = [ComponentTypeEquals(ComponentType.Armour)],
            },
            new UnitComponentSlotDto
            {
                Code = "slot-5",
                DisplayName = "Legs",
                IsVisible = true,
                UIXPosition = 0.6222m,
                UIYPosition = 0.5408m,
                Rules = [ComponentTypeEquals(ComponentType.Armour)],
            },
            new UnitComponentSlotDto
            {
                Code = "slot-6",
                DisplayName = "Equipment 1",
                IsVisible = true,
                UIXPosition = 0.7366m,
                UIYPosition = -0.9521m,
                Rules = [ComponentTypeEquals(ComponentType.Equipment)],
            },
            new UnitComponentSlotDto
            {
                Code = "slot-7",
                DisplayName = "Chest",
                IsVisible = true,
                UIXPosition = 0.0118m,
                UIYPosition = -0.3324m,
                Rules = [ComponentTypeEquals(ComponentType.Armour)],
            },
            new UnitComponentSlotDto
            {
                Code = "training-1",
                DisplayName = "Training 1",
                IsVisible = true,
                UIXPosition = 0.9219m,
                UIYPosition = -0.8366m,
                Rules = [ComponentTypeEquals(ComponentType.Training)],
            },
        ];
    }

    /// <summary>
    /// The equipment that turns a human body into a settler party.
    /// </summary>
    /// <remarks>
    /// The <c>settler</c> tag on this component is the whole mechanism — the template takes its organisation from what is fitted to it. The two founding abilities
    /// ride along so a settler can plant a camp and later a settlement.
    /// </remarks>
    private static UnitComponentDto BuildCampingMaterials()
    {
        return new UnitComponentDto
        {
            Code = "camping-materials",
            DisplayName = "Camping Materials",
            ComponentType = ComponentType.Equipment,
            DesignerImagePath = "/unit-design/equipment/camping-goods_medium.png",
            Weight = 6_000,
            TagCodes = [OrganisationTagCodes.SETTLER, CapabilityTagCodes.CREATE_SETTLEMENT, CapabilityTagCodes.CREATE_EARLY_CAMP, CapabilityTagCodes.CONSPICUOUS],
        };
    }

    /// <summary>
    /// Scout-tagged training that trades nothing for a doubled ability to detect other units.
    /// </summary>
    private static UnitComponentDto BuildScoutTraining()
    {
        return new UnitComponentDto
        {
            Code = "scout-training",
            DisplayName = "Scout Training",
            Description = "Field-craft.",
            ComponentType = ComponentType.Training,
            Weight = 0,
            Detection = 1_000,
            TagCodes = ["scout"],
        };
    }

    /// <summary>
    /// The scout-tagged training the starter scout template actually fits: extra Sight, and Detection that lifts a scout to 10 on the human body.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Shares the <c>scout</c> organisation tag with <c>scout-training</c>, so either resolves the template to the same unled organisation; this one is what the
    /// authored <c>scout</c> template carries.
    /// </para>
    /// <para>
    /// Detection 10 makes one scout watch like 100 ordinary troops in the spotting roll. See "The chance of being spotted" in <c>docs/design/campaign-map/vision.md</c>.
    /// </para>
    /// </remarks>
    private static UnitComponentDto BuildBasicRecon()
    {
        return new UnitComponentDto
        {
            Code = "basic-recon",
            DisplayName = "Basic Recon",
            ComponentType = ComponentType.Training,
            Weight = 0,
            Sight = 1_000,
            Detection = 9_000,
            TagCodes = ["scout"],
        };
    }

    /// <summary>
    /// Training that lets a Unit go up cliffs.
    /// </summary>
    /// <remarks>
    /// Separate from <see cref="BuildAbseiling"/> so that each is worth the body's Training slot. Both are granted by <c>TerrainMasteryHilly</c>.
    /// </remarks>
    private static UnitComponentDto BuildRockClimbing()
    {
        return new UnitComponentDto
        {
            Code = "rock-climbing",
            DisplayName = "Rock Climbing",
            Description = "Going up cliffs.",
            ComponentType = ComponentType.Training,
            Weight = 0,
            TagCodes = [CapabilityTagCodes.ROCK_CLIMBER],
        };
    }

    /// <summary>
    /// Training that lets a Unit go down cliffs.
    /// </summary>
    private static UnitComponentDto BuildAbseiling()
    {
        return new UnitComponentDto
        {
            Code = "abseiling",
            DisplayName = "Abseiling",
            Description = "Going down cliffs.",
            ComponentType = ComponentType.Training,
            Weight = 0,
            TagCodes = [CapabilityTagCodes.ABSEILER],
        };
    }

    /// <summary>
    /// A primitive piercing weapon for the body's primary weapon slot.
    /// </summary>
    private static UnitComponentDto BuildPrimitiveSpear()
    {
        return new UnitComponentDto
        {
            Code = "primitive-spear",
            DisplayName = "Primitive Spear",
            ComponentType = ComponentType.Weapon,
            Weight = 1_000,
            Visibility = 0,
            Weapon = new UnitComponentWeaponDto
            {
                Attack = new DamageProfileDto { Pierce = 1_000 },
                MinimumRange = 0,
                MaximumRange = 0,
            },
        };
    }

    /// <summary>
    /// Stones thrown by hand: a weapon that is nothing but its ammunition.
    /// </summary>
    /// <remarks>
    /// Half the Club's damage, because it can strike from a tile further away.
    /// </remarks>
    private static UnitComponentDto BuildThrowingStones()
    {
        return new UnitComponentDto
        {
            Code = "throwing-stones",
            DisplayName = "Throwing Stones",
            ComponentType = ComponentType.Weapon,
            Weight = 0,
            TagCodes = ["ranged"],
            Weapon = new UnitComponentWeaponDto
            {
                Attack = new DamageProfileDto { Crush = 500 },
                MinimumRange = 1,
                MaximumRange = 2,
                Trajectory = WeaponTrajectory.Arcing,
                DomainModifiers = [new UnitComponentWeaponDomainModifierDto { Domain = DomainType.Land, DamageMultiplier = 1_000 }],
                Ammunition = [new UnitComponentWeaponAmmunitionDto { AssetCode = AssetSeedData.GENERIC_ROCK }]
            },
        };
    }

    /// <summary>
    /// A primitive ranged weapon that fires sling shot.
    /// </summary>
    private static UnitComponentDto BuildSling()
    {
        return new UnitComponentDto
        {
            Code = "sling",
            DisplayName = "Sling",
            ComponentType = ComponentType.Weapon,
            Weight = 0,
            Weapon = new UnitComponentWeaponDto
            {
                Attack = new DamageProfileDto { Crush = 1_000 },
                MinimumRange = 1,
                MaximumRange = 3,
                Trajectory = WeaponTrajectory.Arcing,
                Ammunition = [new UnitComponentWeaponAmmunitionDto { AssetCode = AssetSeedData.SLING_SHOT }]
            },
        };
    }

    /// <summary>
    /// A primitive crushing weapon for the body's primary weapon slot.
    /// </summary>
    /// <remarks>
    /// Its <c>infantry</c> tag is the same commissioned organisation the body already wears, so fitting it settles what an armed design is without changing it.
    /// </remarks>
    private static UnitComponentDto BuildClub()
    {
        return new UnitComponentDto
        {
            Code = "club",
            DisplayName = "Club",
            ComponentType = ComponentType.Weapon,
            DesignerImagePath = @"\unit-design\weapons\melee\wood-club_120px.png",
            Weight = 0,
            Weapon = new UnitComponentWeaponDto
            {
                Attack = new DamageProfileDto { Crush = 1_000 },
                MinimumRange = 0,
                MaximumRange = 0,
            },
        };
    }

    /// <summary>
    /// A primitive poison weapon, whose own organisation tag decides what the design fitting it becomes.
    /// </summary>
    /// <remarks>
    /// <c>ranged</c> overrides the body's <c>infantry</c>: also Commissioned, so a template built on this one is sized by the player's own structure rather than by
    /// the tag, but on far smaller formations than infantry. Being commissioned is also what keeps it catalogue content — game setup spawns only unled starters.
    /// </remarks>
    private static UnitComponentDto BuildBlowPipe()
    {
        return new UnitComponentDto
        {
            Code = "blow-pipe",
            DisplayName = "Blow Pipe",
            ComponentType = ComponentType.Weapon,
            Weight = 1_000,
            TagCodes = ["ranged"],
            Weapon = new UnitComponentWeaponDto
            {
                Attack = new DamageProfileDto { Poison = 1_000 },
                MinimumRange = 0,
                MaximumRange = 0,
            },
        };
    }

    /// <summary>
    /// Builds a slot rule accepting exactly one component type.
    /// </summary>
    private static UnitComponentSlotRuleDto ComponentTypeEquals(ComponentType componentType)
    {
        return new UnitComponentSlotRuleDto
        {
            RuleType = SlotRuleType.ComponentType,
            Operator = SlotRuleOperator.Equals,
            Value = componentType.ToString(),
        };
    }

    /// <summary>
    /// Builds a slot rule accepting any of a comma-separated list of component type names.
    /// </summary>
    /// <remarks>
    /// The value is stored as the raw list string the <c>In</c> operator splits at match time, so the names must match the <see cref="ComponentType"/> members exactly.
    /// </remarks>
    private static UnitComponentSlotRuleDto ComponentTypeIn(string commaSeparatedComponentTypes)
    {
        return new UnitComponentSlotRuleDto
        {
            RuleType = SlotRuleType.ComponentType,
            Operator = SlotRuleOperator.In,
            Value = commaSeparatedComponentTypes,
        };
    }
}
