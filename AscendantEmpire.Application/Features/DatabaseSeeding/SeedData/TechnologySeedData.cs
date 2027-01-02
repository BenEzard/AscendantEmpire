using AscendantEmpire.Application.Features.ForceOrders.Movement;
using AscendantEmpire.BackendContracts.Technologies;
using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Technologies;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// The initial <c>technology.Technology</c> catalogue applied by the database seed.
/// </summary>
/// <remarks>
/// <para>
/// <b>This file is the catalogue.</b> It is authored by hand and is the source of truth - nothing generates it, so an edit goes in here directly and nothing
/// will overwrite it.
/// </para>
/// <para>
/// Matched by code, so re-running the seed renames or re-orders a row rather than duplicating it, and never removes one added by hand. Codes are flat, with no
/// era prefix, and spelled ProperCase with non-alphanumerics stripped. A code is a stable cross-reference key - every prerequisite names one - so renaming a
/// code silently orphans whatever depended on it.
/// </para>
/// <para>
/// SortOrder is left unset throughout and derived from list position, so the order entries appear in here is the order they appear in game. The list is
/// ordered by depth and then by code, which puts the roots first and normally writes a prerequisite before the technology that needs it; the upsert resolves
/// prerequisites across the whole batch, so that ordering is a courtesy to readers rather than a requirement, and a repair that leaves a technology at its
/// original cost may legitimately point it at a prerequisite further down. Icon paths are left unset until artwork exists.
/// </para>
///
/// <para><b>What is still a placeholder:</b></para>
/// <list type="bullet">
///   <item><description>
///     <b>Eras.</b> Everything is <c>TechnologyEra.Stone</c>, which is certainly wrong for the later entries: Copper, Metallurgy, Writing, Banking and
///     Brickworks are not Stone-age technologies. Era only matters to the <c>RandomisedEqual</c> requirement generator, which is not implemented, so nothing
///     reads it yet - but it wants assigning before that lands.
///   </description></item>
///   <item><description>
///     <b>Research costs.</b> Round numbers, not balance decisions, and the one thing in here a reader should not trust.
///   </description></item>
///   <item><description>
///     <b>Experience sources.</b> 61 technologies draw on a seeded <c>ExperienceType</c>, named in <c>ExperienceTypeCodes</c> and matching the "Bonus:"
///     annotation in their description. The rest are directed-only, because nothing connects them to a kind of experience yet.
///   </description></item>
///   <item><description>
///     <b>Grants.</b> Fifty entries carry <c>Gives:</c>, <c>Asset:</c>, <c>Unit:</c>, <c>Building:</c>, <c>Specialist:</c> or <c>Action:</c>
///     annotations in their <c>Description</c>. Almost none of them name anything that exists in the Asset, unit-component or template catalogues, so they
///     cannot become <c>TechnologyGrant</c> rows - the upsert would reject the batch for an unresolvable target. <b>The annotation text is kept verbatim</b>
///     so the information is here when those targets exist, and wiring them up means growing <c>TechnologySeedStep.DependsOn</c> to cover whichever
///     catalogues they point at.
///   </description></item>
///   <item><description>
///     <b>Acquisition costs.</b> None. <c>AssetBank</c> and <c>AssetBankBalance</c> are mapped now, but nothing credits a balance and no drawdown service
///     spends from one, so a technology with cost rows could still not be unlocked at all.
///   </description></item>
/// </list>
/// </remarks>
internal static class TechnologySeedData
{
    /// <summary>
    /// Builds the whole technology catalogue.
    /// </summary>
    public static IReadOnlyCollection<UpsertTechnologyDto> Build()
    {
        return
        [
            new UpsertTechnologyDto
            {
                Code = "Banking",
                DisplayName = "Banking",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyCurrency" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CeramicArt",
                DisplayName = "Ceramic Art",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BasicCeramics" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CookingPots",
                DisplayName = "Cooking Pots",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Metallurgy" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CourtingBehaviour",
                DisplayName = "Courting Behaviour",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "OralTradition" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CropRotation",
                DisplayName = "Crop Rotation",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Horticulture" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyConscription",
                DisplayName = "Early Conscription",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FundamentalsOfMilitaryService" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ExpertMobileScavengers",
                DisplayName = "Expert Mobile Scavengers",
                Description = "(Extract 10% of tile on the move)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MobileScavenging" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AdvancedHuntingSkills" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "FireMaking",
                DisplayName = "Fire-Making",
                Era = TechnologyEra.Stone,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Exploration"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "FishPonds",
                DisplayName = "Fish Ponds",
                Description = "Building: Fish Pond on shore/river",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MediumScaleConstructionProjects" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FishTraps" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "FundamentalsOfMilitaryService",
                DisplayName = "Fundamentals of Military Service",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalWarfare" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HorseRiding",
                DisplayName = "Horse Riding",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HorseDomestication" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HorseShoe",
                DisplayName = "Horse Shoe",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HorseRiding" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CalvaryTactics",
                DisplayName = "Calvary Tactics",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HorseRiding" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Horticulture",
                DisplayName = "Horticulture",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "VegetablePlots" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "IntensiveGathering",
                DisplayName = "Intensive Gathering",
                Description = "Bonus: Foraging",
                Era = TechnologyEra.Stone,
                ExperienceRequired = 10,
                ExperienceTypeCodes = ["Extraction.Foraging"],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Forage,
                        PercentValue = 20
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "IntroducedSpecies",
                DisplayName = "Introduced Species",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CageTraps", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "ConibearTrap", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FootholdTrap", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TrappingPit", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Snares", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Language",
                DisplayName = "Language",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Diplomacy"]
            },
            new UpsertTechnologyDto
            {
                Code = "MediumScaleConstructionProjects",
                DisplayName = "Medium Scale Construction Projects",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalProjects" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "LargeScaleConstructionProjects",
                DisplayName = "Large Scale Construction Projects",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MediumScaleConstructionProjects" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Terraces",
                DisplayName = "Terraces",
                Description = "Increased farming on hills",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LargeScaleConstructionProjects" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Horticulture" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Causeways",
                DisplayName = "Causeways",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LargeScaleConstructionProjects" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Horticulture" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Metallurgy",
                DisplayName = "Metallurgy",
                Description = "Building: Blacksmith",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CharcoalKiln" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Blacksmith",
                DisplayName = "Blacksmith",
                Description = "Specialist: Apprentice, Journeyman, Blacksmith",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Metallurgy" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Swordsmith",
                DisplayName = "Swordsmith",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Blacksmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Fuller",
                DisplayName = "Fuller",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Swordsmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Indexing",
                DisplayName = "Indexing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Swordsmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Pommel",
                DisplayName = "Pommel",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Swordsmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Guard",
                DisplayName = "Guard",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Swordsmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CeratedEdges",
                DisplayName = "Cerated Edges",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Swordsmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SmithsWagon",
                DisplayName = "Smith's Wagon",
                Description = "Mobile smith shop",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Blacksmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Locksmith",
                DisplayName = "Locksmith",
                Description = "Specialist: Locksmith",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Blacksmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Arnmourer",
                DisplayName = "Armourer",
                Description = "Specialist: Armourer",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Blacksmith" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "MobileScavenging",
                DisplayName = "Mobile Scavenging",
                Description = "(Extract 5% of tile on the move)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HorseRiding" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "IntensiveGathering" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "NaturalExploration",
                DisplayName = "Natural Exploration",
                Description = "Gives: Scout (from Roving Band unit)",
                Era = TechnologyEra.Stone,
                ExperienceRequired = 20,
                ExperienceTypeCodes = ["Exploration"],
                YieldModifierGrants =
                [
                    // Increate Wood, Stone and Bone yields by 100% for all tiles
                    new UpsertTechnologyYieldModifierGrantDto 
                    { 
                        Resource = TileResource.Wood, 
                        PercentValue = 100 
                    },
                    new UpsertTechnologyYieldModifierGrantDto {
                        Resource = TileResource.Stone,
                        PercentValue = 100
                    },
                    new UpsertTechnologyYieldModifierGrantDto 
                    { 
                        Resource = TileResource.Bone, 
                        PercentValue = 100 
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Pastoralist",
                DisplayName = "Pastoralist",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalTaming" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PoliticalOrganisation",
                DisplayName = "Political Organisation",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PrimitiveCrafting1",
                DisplayName = "Primitive Crafting 1",
                Era = TechnologyEra.Stone,
                ExperienceRequired = 10,
                ExperienceTypeCodes = ["Exploration"],
            },
            new UpsertTechnologyDto
            {
                Code = "PrimitiveSymbolism",
                DisplayName = "Primitive Symbolism",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyBeliefSystems" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PropertyOwnership",
                DisplayName = "Property Ownership",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CityLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Numbers",
                DisplayName = "Numbers",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Language" }
                ]
            },

            new UpsertTechnologyDto
            {
                Code = "EarlyCurrency",
                DisplayName = "Early Currency",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Numbers" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SailAndMastExpensive",
                DisplayName = "Sail and mast (expensive)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "OutriggerCanoe" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ShrunkenHeads",
                DisplayName = "Shrunken Heads",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "DeathRites" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SkullRacks",
                DisplayName = "Skull Racs",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "DeathRites" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SmithsGuild",
                DisplayName = "Smith's Guild",
                Description = "(on 5th Blacksmith's shop) Building: Blacksmith's Guild, Specialists: Master Blacksmith",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Metallurgy" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Guilds" }
                ]
            },

            new UpsertTechnologyDto
            {
                Code = "Guilds",
                DisplayName = "Guild",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CityLeadership" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Tattoos",
                DisplayName = "Tattoos",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Ceremonies" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Temples",
                DisplayName = "Temples",
                Description = "Gives Priests",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Shrines" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Altars",
                DisplayName = "Altars",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Shrines" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Shrines",
                DisplayName = "Shrines",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyBeliefSystems" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Writing",
                DisplayName = "Writing",
                Description = "Gives: Scribes",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "OralTradition" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Acclimitisation",
                DisplayName = "Acclimitisation",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "AdvancedHuntingSkills",
                DisplayName = "Advanced Hunting Skills",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BandLeadership",
                DisplayName = "Band Leadership",
                Description = "Action: Can split Roving Band unit down to the minimum band size",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Language" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BoneTools",
                DisplayName = "Bone Tools",
                Description = "Gives: Bone Knife Bone resource from Tiles",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PrimitiveCrafting1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BasicCeramics",
                DisplayName = "Basic Ceramics",
                Description = "Build: Kiln",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CommonCharcoal",
                DisplayName = "Common Charcoal",
                Description = "Building: Charcoal Pile",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Briquettes",
                DisplayName = "Briquettes",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CommonCharcoal" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ActivatedCharcoal",
                DisplayName = "Activated Charcoal",
                Description = "for medical purposes",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CommonCharcoal" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CompoundInterest",
                DisplayName = "Compound Interest",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Banking" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyDiplomacy",
                DisplayName = "Early Diplomacy",
                Description = "Can: Give gifts",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 9,
                ExperienceTypeCodes = ["Diplomacy"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Language" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyIndustrialFiring",
                DisplayName = "Early Industrial Firing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyPlantDomestication",
                DisplayName = "Early Plant Domestication",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "IntensiveGathering" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ForestGardening",
                DisplayName = "Forest Gardening",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "IntensiveGathering" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "GrassTools",
                DisplayName = "Grass Tools",
                Description = "Uncovers: Bamboo",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PrimitiveCrafting1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Papyrus",
                DisplayName = "Papyrus",
                Description = "Uncovers: Papyrus",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "GrassTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HabitatFamiliarisation",
                DisplayName = "Habitat Familiarisation",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HerbLore",
                DisplayName = "Herb Lore",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Ingenuity",
                DisplayName = "Ingenuity",
                Description = "Smart allocation - Experience Research",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PrimitiveCrafting1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Jewellery",
                DisplayName = "Jewellery",
                Description = "Gives: Jewellery",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PrimitiveCrafting1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "MineralsI",
                DisplayName = "Minerals I",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Mining1",
                DisplayName = "Mining 1",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "IntensiveGathering" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Ochre",
                DisplayName = "Ochre",
                Description = "Gives: Hematite",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "OralTradition",
                DisplayName = "Oral Tradition",
                Description = "Specialist: Story Teller Define: Empire Bonus",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Language" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PitFiring",
                DisplayName = "Pit Firing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Shellfish",
                DisplayName = "Shellfish",
                Description = "(with coastal settlement)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "IntensiveGathering" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SmallGameHunting",
                DisplayName = "Small Game Hunting",
                Description = "Gets: Hunt",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" }
                ],
                Grants =
                [
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.POULTRY },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.EGGS },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.FEATHERS },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "game-birds" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "junglefowl" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Hunt,
                        PercentValue = 50
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SmokeHouse",
                DisplayName = "Smoke House",
                Description = "Trade Item: Meat & Fish",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "StoneTools",
                DisplayName = "Stone Tools",
                Description = "Gives: Flint",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PrimitiveCrafting1" }
                ],
                Grants = [new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.UnitComponent, TargetCode = "throwing-stones" }]
            },
            new UpsertTechnologyDto
            {
                Code = SwimmingRules.TECHNOLOGY_CODE,
                DisplayName = "Swimming",
                Description = "(with river/ocean) Bonus: Cross River action",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "OceanMastery",
                DisplayName = "Ocean Mastery",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "OceanNative" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "WoodTools",
                DisplayName = "Wood Tools",
                Description = "Gives: Throwing Spear Resource: Wood from Tiles",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PrimitiveCrafting1" }
                ],
                Grants =
                [
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.UnitComponent, TargetCode = "club" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.UnitComponent, TargetCode = "primitive-spear" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Gourds",
                DisplayName = "Gourds",
                Description = "Gives: Gourds asset",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "StoneTools", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "WoodResin",
                DisplayName = "Wood Resin",
                Description = "Gives: Resin from Wood",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TippedSpear",
                DisplayName = "Tipped Spear",
                Description = "Gives component: Tipped Spear",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodResin" },
                    // TODO: Lashings?
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "StoneTools", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BoneTools", PrerequisiteKind = TechnologyPrerequisiteKind.Optional },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Awls",
                DisplayName = "Awls",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BoneTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BasicShelterConstruction",
                DisplayName = "Basic Shelter Construction",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "GrassTools",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Language" },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "WoodTools",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeSkillArid",
                DisplayName = "Biome Skill - Arid",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Arid, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Arid"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Acclimitisation" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Hunt,
                        BiomeTypeId = BiomeType.Arid,
                        PercentValue = 20
                    },
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Forage,
                        BiomeTypeId = BiomeType.Arid,
                        PercentValue = 20
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeSkillForest",
                DisplayName = "Biome Skill - Forest",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Forest, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Forest"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Acclimitisation" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Hunt,
                        BiomeTypeId = BiomeType.Forest,
                        PercentValue = 20
                    },
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Forage,
                        BiomeTypeId = BiomeType.Forest,
                        PercentValue = 20
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeSkillGrassland",
                DisplayName = "Biome Skill - Grassland",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Grassland, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Grassland"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Acclimitisation" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Hunt,
                        BiomeTypeId = BiomeType.Grassland,
                        PercentValue = 20
                    },
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Forage,
                        BiomeTypeId = BiomeType.Grassland,
                        PercentValue = 20
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeSkillJungle",
                DisplayName = "Biome Skill - Jungle",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Jungle, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Jungle"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Acclimitisation" }
                ],
                                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Hunt,
                        BiomeTypeId = BiomeType.Jungle,
                        PercentValue = 20
                    },
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Forage,
                        BiomeTypeId = BiomeType.Jungle,
                        PercentValue = 20
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeSkillWoodland",
                DisplayName = "Biome Skill - Woodland",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Woodland, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Woodland"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Acclimitisation" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Hunt,
                        BiomeTypeId = BiomeType.Woodland,
                        PercentValue = 20
                    },
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Forage,
                        BiomeTypeId = BiomeType.Woodland,
                        PercentValue = 20
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BlowPipe",
                DisplayName = "Blow Pipe",
                Description = "Gives: Blow Pipe",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BoneTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BogOre",
                DisplayName = "Bog Ore",
                Description = "Gives: Bog Ore",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Brickworks",
                DisplayName = "Brickworks",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyIndustrialFiring" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Ceremonies",
                DisplayName = "Ceremonies",
                Description = "Gives feathered headdress (although should also need birds???)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Shrines" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Animinism",
                DisplayName = "Animinism",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyBeliefSystems" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Totenism",
                DisplayName = "Totenism",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalWorship" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CharcoalKiln",
                DisplayName = "Charcoal Kiln",
                Description = "Specialist: Collier Building: Charcoal Kiln (60% charcoal by volume up to 90%)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CommonCharcoal" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Chopper",
                DisplayName = "Chopper",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Woodcutting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "StoneTools" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto 
                    { 
                        Resource = TileResource.Wood, 
                        PercentValue = 200 
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Clay",
                DisplayName = "Clay",
                Description = "Gives: Clay",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Copper",
                DisplayName = "Copper",
                Description = "Gives: Copper",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Corn",
                DisplayName = "Corn",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyPlantDomestication" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "DiggingStick",
                DisplayName = "Digging Stick",
                Description = "Bonus: Foraging",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Foraging"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Diving",
                DisplayName = "Diving",
                Description = "Asset: Pearl (on coastal)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Swimming" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyBeliefSystems",
                DisplayName = "Early Belief Systems",
                Description = "Gives witchdoctor",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "OralTradition" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyConstruction",
                DisplayName = "Early Construction",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyTrade",
                DisplayName = "Early Trade",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyDiplomacy" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Fishing",
                DisplayName = "Fishing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ],
                Grants = [new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "fish" }],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Fish,
                        BiomeTypeId = BiomeType.Coastal,
                        FlatValue = 30
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Gold",
                DisplayName = "Gold",
                Description = "Gives: Gold",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HabitatModification",
                DisplayName = "Habitat Modification",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HabitatFamiliarisation" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HideScrapers",
                DisplayName = "Hide Scrapers",
                Description = "Gives: Raw Hides",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 3,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BoneTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Hooks",
                DisplayName = "Hooks",
                Description = "Bonus: Fishing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Fishing"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BoneTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Lead",
                DisplayName = "Lead",
                Description = "Asset: Lead Distribution: Lead (from Stone and Wood) Trade Item: Lead",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Malachite",
                DisplayName = "Malachite",
                Description = "Asset: Malachite",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "MediumGameHunting",
                DisplayName = "Medium Game Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" }
                ],
                Grants =
                [
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.MUTTON },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.GOAT_MEAT },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.PORK },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.CANINE_MEAT },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.VENISON },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.ANTLER },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "sheep" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "ibex" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "wild-boar" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "wolves" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "wild-reindeer" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "MultiPieceTools",
                DisplayName = "Multi-Piece Tools",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "StoneTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Poisons",
                DisplayName = "Poisons",
                Description = "Bonus: Hunting Asset, Trade Good: Poison Battle Action: Poison Weapons",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HerbLore" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PreparedCoreTechniques",
                DisplayName = "Prepared Core Techniques",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "StoneTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PrimitiveMusicalInstruments",
                DisplayName = "Primitive Musical Instruments",
                Description = "Asset: Musical Instrument (Level 1)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BoneTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ScentManagement",
                DisplayName = "Scent Management",
                Description = "Bonus: Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AdvancedHuntingSkills" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Silver",
                DisplayName = "Silver",
                Description = "Gives: Silver",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Spear",
                DisplayName = "Spear",
                Description = "Gives: Spear",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Squash",
                DisplayName = "Squash",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyPlantDomestication" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TerrainSkillHilly",
                DisplayName = "Terrain Skill - Hilly",
                Description = "",
                Requirements =
                [
                    new UpsertTechnologyRequirementDto
                    {
                        Kind = TechnologyRequirementKind.SettlementCount,
                        CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly,
                        RequiredCount = 1
                    }
                ],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HabitatFamiliarisation" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "OceanFamiliarity",
                DisplayName = "Ocean Familiarity",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HabitatFamiliarisation" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "OutriggerCanoe" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Fish,
                        BiomeTypeId = BiomeType.Ocean,
                        FlatValue = 16
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "OceanNative",
                DisplayName = "Ocean Native",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "OceanFamiliarity" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CoastalMastery" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TerrainSkillPlain",
                DisplayName = "Terrain Skill - Plain",
                Description = "",
                Requirements =
                [
                    new UpsertTechnologyRequirementDto
                    {
                        Kind = TechnologyRequirementKind.SettlementCount,
                        CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                        RequiredCount = 1
                    }
                ],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HabitatFamiliarisation" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ThrowingStick",
                DisplayName = "Throwing Stick",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WoodTools" }
                ],
                MapResourceYieldGrants =
                [
                    new UpsertTechnologyMapResourceYieldGrantDto { MapResourceTypeCode = "game-birds", MaximumBonusPercent = 10 },
                    new UpsertTechnologyMapResourceYieldGrantDto { MapResourceTypeCode = "junglefowl", MaximumBonusPercent = 10 }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Tin",
                DisplayName = "Tin",
                Description = "Asset: Tin Distribution: Tin (from Stone and Wood) Trade Item: Tin",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MineralsI" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TrackingLevel1",
                DisplayName = "Tracking (Level 1)",
                Description = "Ability: Tracking",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AdvancedHuntingSkills" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Trapping",
                DisplayName = "Trapping",
                Description = "Bonus: Hunting Specialist: Trapper",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AdvancedHuntingSkills" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TribalLeadership",
                DisplayName = "Tribal Leadership",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BandLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Roads",
                DisplayName = "Roads",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CityLeadership",
                DisplayName = "City Leadership",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "RegionalLeadership",
                DisplayName = "Regional Leadership",
                Description = "On 5th city",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CityLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EmpireLeadership",
                DisplayName = "Empire Leadership",
                Description = "On 10th city",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "RegionalLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TribalMedicine",
                DisplayName = "Tribal Medicine",
                Description = "Asset, Trade Good: Medicine (passive creation)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HerbLore" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TribalWarfare",
                DisplayName = "Tribal Warfare",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BandLeadership" }
                ],
                OfficerRankGrants = [new UpsertTechnologyOfficerRankGrantDto { MovementDomain = DomainType.Land, Level = 2 }]
            },
            new UpsertTechnologyDto
            {
                Code = "VegetablePlots",
                DisplayName = "Vegetable Plots",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "ForestGardening" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Weaving",
                DisplayName = "Weaving",
                Description = "Bonus: Foraging rate",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Foraging"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "GrassTools" }
                ],
                Grants = [new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.BASKET }]
            },
            new UpsertTechnologyDto
            {
                Code = "Wheat",
                DisplayName = "Wheat",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyPlantDomestication" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "AnimalTaming",
                DisplayName = "Animal Taming",
                Description = "Bonus: Settlement Defence Food: Dog Building: Animal Enclosure",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "NaturalExploration" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "AnimalWorship",
                DisplayName = "Animal worship",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyBeliefSystems" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Antidotes",
                DisplayName = "Antidotes",
                Description = "Specialist: Healer (bonus passive Tribal Medicine production)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Poisons" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalMedicine" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeExpertiseArid",
                DisplayName = "Biome Expertise - Arid",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Arid, RequiredCount = 3 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Arid"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillArid" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeExpertiseForest",
                DisplayName = "Biome Expertise - Forest",
                Description = "Gives: Asset Amber",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Forest, RequiredCount = 3 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Forest"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillForest" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeExpertiseGrassland",
                DisplayName = "Biome Expertise - Grassland",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Grassland, RequiredCount = 3 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Grassland"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillGrassland" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeExpertiseJungle",
                DisplayName = "Biome Expertise - Jungle",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Jungle, RequiredCount = 3 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Jungle"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillJungle" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeExpertiseWoodland",
                DisplayName = "Biome Expertise - Woodland",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Woodland, RequiredCount = 3 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Woodland"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillWoodland" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CageTraps",
                DisplayName = "Cage Traps",
                Description = "Bonus: Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CavePaintings",
                DisplayName = "Cave Paintings",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyBeliefSystems" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Ochre" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ClayPit",
                DisplayName = "Clay Pit",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Clay" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Mining1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ConibearTrap",
                DisplayName = "Conibear Trap",
                Description = "Bonus: Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "DeadFall",
                DisplayName = "Dead-Fall",
                Description = "Bonus: Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "StoneTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "DeathRites",
                DisplayName = "Death Rites",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyBeliefSystems" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Rituals",
                DisplayName = "Rituals",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Ceremonies" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "RitualSacrifice",
                DisplayName = "Ritual Sacrifice",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Rituals" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "RitualVessels",
                DisplayName = "Ritual Vessels",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Rituals" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyFarming",
                DisplayName = "Early Farming",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "Corn",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "Squash",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "Wheat",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Engraving",
                DisplayName = "Engraving",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Awls" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "FireHardening",
                DisplayName = "Fire-Hardening",
                Description = "Bonus: Club & Spear",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Spear" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "FishTraps",
                DisplayName = "Fish Traps",
                Description = "Bonus: Fishing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Fishing"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Fishing" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Weaving" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "FootholdTrap",
                DisplayName = "Foothold Trap",
                Description = "Bonus: Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Furs",
                DisplayName = "Furs",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Awls" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MediumGameHunting" }
                ],
                Grants =
                [
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.FURS }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "GrassClothing",
                DisplayName = "Grass Clothing",
                Description = "Culture Points",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Weaving" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HandAxe",
                DisplayName = "Hand Axe",
                Description = "Gives: Hand Axe Bonus: Foraging",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Foraging"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Chopper" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MultiPieceTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Harpoons",
                DisplayName = "Harpoons",
                Description = "Bonus: Fishing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Fishing"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Fishing" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Spear" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Knapping",
                DisplayName = "Knapping",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PreparedCoreTechniques" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "StandingMilitary",
                DisplayName = "Standing Military",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalWarfare" }
                ],
                OfficerRankGrants = [new UpsertTechnologyOfficerRankGrantDto { MovementDomain = DomainType.Land, Level = 3 }]
            },
            new UpsertTechnologyDto
            {
                Code = "MilitarySocieties",
                DisplayName = "Military Societies",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalWarfare" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Mulching",
                DisplayName = "Mulching",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "VegetablePlots" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PunjiSticks",
                DisplayName = "Punji Sticks",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Rafts",
                DisplayName = "Rafts",
                Description = "Action: Cross River",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyConstruction" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.RiverFish,
                        PercentValue = 20
                    },
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Fish,
                        BiomeTypeId = BiomeType.Coastal,
                        FlatValue = 5
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "RaidingParties",
                DisplayName = "Raiding Parties",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalWarfare" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "RawSinews",
                DisplayName = "Raw Sinews",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PrimitiveCrafting1" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Weaving" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SeasonalTrade",
                DisplayName = "Seasonal Trade",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyTrade" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ShadeManagement",
                DisplayName = "Shade Management",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillArid" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SlashingBurning",
                DisplayName = "Slashing & Burning",
                Description = "Bonus: Foraging",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Foraging"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HabitatModification" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "IntensiveGathering" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SnakePits",
                DisplayName = "Snake Pits",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SpearThrowers",
                DisplayName = "Spear Throwers",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MultiPieceTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Spear" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TerrainExpertiseHilly",
                DisplayName = "Terrain Expertise - Hilly",
                Description = "",
                Requirements =
                [
                    new UpsertTechnologyRequirementDto
                    {
                        Kind = TechnologyRequirementKind.SettlementCount,
                        CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly,
                        RequiredCount = 3
                    }
                ],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TerrainSkillHilly" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TerrainExpertisePlain",
                DisplayName = "Terrain Expertise - Plain",
                Description = "",
                Requirements =
                [
                    new UpsertTechnologyRequirementDto
                    {
                        Kind = TechnologyRequirementKind.SettlementCount,
                        CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                        RequiredCount = 3
                    }
                ],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TerrainSkillPlain" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TheMace",
                DisplayName = "The Mace",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TigerTraps",
                DisplayName = "Tiger Traps",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TrappingPit",
                DisplayName = "Trapping Pit",
                Description = "Bonus: Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TribalProjects",
                DisplayName = "Tribal Projects",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TribalLeadership" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "WaterConservation",
                DisplayName = "Water Conservation",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillArid" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Adzes",
                DisplayName = "Adzes",
                Description = "Bonus: Farming & Woodcutting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Woodcutting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HandAxe" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "AnimalDomestication",
                DisplayName = "Animal Domestication",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalTaming" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BambooStakes",
                DisplayName = "Bamboo Stakes",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "GrassTools" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Knapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeMasteryArid",
                DisplayName = "Biome Mastery - Arid",
                Description = "(attack bonus on the tile)",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Arid, RequiredCount = 5 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Arid"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeExpertiseArid" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeMasteryForest",
                DisplayName = "Biome Mastery - Forest",
                Description = "(attack bonus on the tile)",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Forest, RequiredCount = 5 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Forest"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeExpertiseForest" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeMasteryGrassland",
                DisplayName = "Biome Mastery - Grassland",
                Description = "(attack bonus on the tile)",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Grassland, RequiredCount = 5 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Grassland"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeExpertiseGrassland" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeMasteryJungle",
                DisplayName = "Biome Mastery - Jungle",
                Description = "(attack bonus on the tile)",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Jungle, RequiredCount = 5 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Jungle"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeExpertiseJungle" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeMasteryWoodland",
                DisplayName = "Biome Mastery - Woodland",
                Description = "(attack bonus on the tile)",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Woodland, RequiredCount = 5 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Woodland"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeExpertiseWoodland" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeSkillDesert",
                DisplayName = "Biome Skill - Desert",
                Description = "",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Desert, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Desert"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "ShadeManagement" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WaterConservation" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "EarlyGlass",
                DisplayName = "Early Glass",
                Description = string.Empty,
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillDesert" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "FireMaking" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ModernGlass",
                DisplayName = "Modern Glass",
                Description = string.Empty,
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyGlass" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Tin" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BurialMounds",
                DisplayName = "Burial Mounds",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "DeathRites" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Cannabilism",
                DisplayName = "Cannabilism",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "DeathRites" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Domestication2",
                DisplayName = "Domestication 2",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalTaming" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MediumGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HuntingBirds",
                DisplayName = "Hunting Birds",
                Description = "Asset: Hunting Birds Specialist: Bird Catcher",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalTaming" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HuntingBow",
                DisplayName = "Hunting Bow",
                Description = "Weapon: Hunting Bow Asset: Arrows",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "MultiPieceTools",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "RawSinews",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Irrigation",
                DisplayName = "Irrigation",
                Description = "Build: Irrigation Project",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyFarming" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MediumScaleConstructionProjects" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ObservationalMethods",
                DisplayName = "Observational Methods",
                Description = "Smart allocation - Diffusion Research",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SeasonalTrade" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PoultryFarming1",
                DisplayName = "Poultry Farming 1",
                Description = "Asset: Birds Action: Domesticate Birds Building: Bird Cages",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalTaming" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PrimitiveKnife",
                DisplayName = "Primitive Knife",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HideScrapers" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Knapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ProtectiveClothing",
                DisplayName = "Protective Clothing",
                Description = "Action: Can settle Cold region No damage in cold terrain",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Furs" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LargeGameHunting" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "RegularTrade",
                DisplayName = "Regular Trade",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SeasonalTrade" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "RitualDefleshing",
                DisplayName = "Ritual Defleshing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "DeathRites" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Rope",
                DisplayName = "Rope",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "RawSinews" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Sling",
                DisplayName = "Sling",
                Description = "Weapon: Sling, Specialist: Slinger",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "RawSinews" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Weaving" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "StoneTipping",
                DisplayName = "Stone-Tipping",
                Description = "Bonus: Spear, Axe, Bow",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Knapping" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MultiPieceTools" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TerrainMasteryHilly",
                DisplayName = "Terrain Mastery - Hilly",
                Description = "(attack bonus)",
                Requirements =
                [
                    new UpsertTechnologyRequirementDto
                    {
                        Kind = TechnologyRequirementKind.SettlementCount,
                        CampaignMapGeographyTypeId = CampaignMapGeographyType.Hilly,
                        RequiredCount = 5
                    }
                ],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TerrainExpertiseHilly" }
                ],
                Grants =
                [
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.UnitComponent, TargetCode = "rock-climbing" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.UnitComponent, TargetCode = "abseiling" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TerrainMasteryPlain",
                DisplayName = "Terrain Mastery - Plain",
                Description = "(attack bonus)",
                Requirements =
                [
                    new UpsertTechnologyRequirementDto
                    {
                        Kind = TechnologyRequirementKind.SettlementCount,
                        CampaignMapGeographyTypeId = CampaignMapGeographyType.Flat,
                        RequiredCount = 5
                    }
                ],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TerrainExpertisePlain" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Tombs",
                DisplayName = "Tombs",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "DeathRites" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ArrowNock",
                DisplayName = "Arrow Nock",
                Description = "Bonus: bow damage",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HuntingBow" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "ArrowWrench",
                DisplayName = "Arrow Wrench",
                Description = "bonus: arrow production",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HuntingBow" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BambooWhip",
                DisplayName = "Bamboo Whip",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BambooStakes" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BiomeMasteryDesert",
                DisplayName = "Biome Mastery - Desert",
                Description = "(attack bonus on the tile)",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Desert, RequiredCount = 5 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Biome.Desert"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BiomeSkillDesert" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "BowSilencer",
                DisplayName = "Bow Silencer",
                Description = "bonus: hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HuntingBow" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Canoe",
                DisplayName = "Canoe",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Adzes" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Rafts" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Fish,
                        BiomeTypeId = BiomeType.Coastal,
                        FlatValue = 5
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "WarmClothing",
                DisplayName = "Warm Clothing",
                Description = "(on 1st settlement in Tundra)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Furs" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PolarSkill",
                DisplayName = "Polar Skill",
                Description = "Reduction of negative effects of cold",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Tundra, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Acclimitisation" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "ProtectiveClothing" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PolarExperience",
                DisplayName = "Polar Experience",
                Description = "Reduction of negative effects of cold",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Tundra, RequiredCount = 3 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PolarSkill" },
                ]
            },
                      new UpsertTechnologyDto
            {
                Code = "Javelin",
                DisplayName = "Javelin",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Spear" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "DogDomestication",
                DisplayName = "Dog Domestication",
                Description = "Asset: Dogs Dog breeding option",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalDomestication" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "MediumGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Fletching",
                DisplayName = "Fletching",
                Description = "Bonus: bow damage",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HuntingBow" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "SmallGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "GoatDomestication",
                DisplayName = "Goat Domestication",
                Description = "Action: Domesticate Goats",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Domestication2" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Hoe",
                DisplayName = "Hoe",
                Description = "Bonus: Gathering",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Foraging"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Adzes" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HorseDomestication",
                DisplayName = "Horse Domestication",
                Description = "Action: Domesticate Horses",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalDomestication" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "LargeGameHunting",
                DisplayName = "Large Game Hunting",
                Description = "Unit: Hunting Party",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "HuntingBow",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "SpearThrowers",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                ],
                Grants =
                [
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.CAMEL_MEAT },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.EQUINE_MEAT },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.BEEF },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.Asset, TargetCode = AssetSeedData.BIG_GAME_MEAT },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "bison" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "camels" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "horses" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "donkeys" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "elephants" },
                    new UpsertTechnologyGrantDto { TargetType = TechnologyGrantTargetType.MapResourceType, TargetCode = "wild-water-buffalo" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "LeadSlingShot",
                DisplayName = "Lead Sling Shot",
                Description = "Ammo: Lead Balls (from Lead) Bonus: Sling damage and range",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Lead" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Sling" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "LongBow",
                DisplayName = "Long Bow",
                Description = "Weapon: Long Bow",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HuntingBow" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Lures",
                DisplayName = "Lures",
                Description = "Bonus: Fishing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Fishing"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Fishing" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PoultryFarming1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PigDomestication",
                DisplayName = "Pig Domestication",
                Description = "Action: Domesticate Pigs",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Domestication2" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "QuiltedArmour",
                DisplayName = "Quilted Armour",
                Description = "Gives: Quilted Armour",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Awls" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PoultryFarming1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SheepDomestication",
                DisplayName = "Sheep Domestication",
                Description = "Action: Domesticate Sheep",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Domestication2" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Snares",
                DisplayName = "Snares",
                Description = "Bonus: Hunting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Rope" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Trapping" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PolarExpertise",
                DisplayName = "Polar Expertise",
                Description = "(Tundra level3, Ice level 1; on 1st settlement on Ice)",
                Requirements = [new UpsertTechnologyRequirementDto { Kind = TechnologyRequirementKind.SettlementCount, BiomeTypeId = BiomeType.Ice, RequiredCount = 1 }],
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PolarExperience" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "WarmShelterConstruction" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "ProtectiveClothing" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PolarVeteran",
                DisplayName = "Polar Veteran",
                Description = "(Ice level 2, on 3rd settlement on Ice)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PolarExpertise" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CoastalFamiliarity",
                DisplayName = "Coastal Familiarity",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Canoe" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HabitatFamiliarisation" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Fish,
                        BiomeTypeId = BiomeType.Coastal,
                        FlatValue = 10
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Domestication3",
                DisplayName = "Domestication 3",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Domestication2" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LargeGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HorseBow",
                DisplayName = "Horse Bow",
                Description = "Weapon: Horse Bow",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "ArrowNock" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HorseRiding" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "HuntingDogs",
                DisplayName = "Hunting Dogs",
                Description = "Bonus: Hunting +25% Detection Chassis: Man with Hunting Dog",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "DogDomestication" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "LeatherTanning",
                DisplayName = "Leather Tanning",
                Description = "Building: Drying Racks",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LargeGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Nets",
                DisplayName = "Nets",
                Description = "Bonus Fishing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Fishing"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Fishing" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Snares" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "OutriggerCanoe",
                DisplayName = "Outrigger Canoe",
                Description = "",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Canoe" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Fishing" }
                ],
                YieldModifierGrants =
                [
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Fish,
                        BiomeTypeId = BiomeType.Coastal,
                        FlatValue = 10
                    },
                    new UpsertTechnologyYieldModifierGrantDto
                    {
                        Resource = TileResource.Fish,
                        BiomeTypeId = BiomeType.Ocean,
                        FlatValue = 80
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PersistenceHunting",
                DisplayName = "Persistence Hunting",
                Description = "Bonus: Hunting Training: Endurance (movement bonus)",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                ExperienceRequired = 2,
                ExperienceTypeCodes = ["Extraction.Hunting"],
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LargeGameHunting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "WarCanoe",
                DisplayName = "War Canoe",
                Description = "Unit Design Base: War Canoe",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Canoe" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "WarmShelterConstruction",
                DisplayName = "Warm Shelter Construction",
                Description = "Action: Can create a settlement in a cold region",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "BasicShelterConstruction" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PolarSkill" },
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CamelDomestication",
                DisplayName = "Camel Domestication",
                Description = "Action: Domesticate Camels",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Domestication3" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CattleDomestication",
                DisplayName = "Cattle Domestication",
                Description = "Action: Domesticate Cattle",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Domestication3" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PolarMastery",
                DisplayName = "Polar Mastery",
                Description = "(Ice level 3, on 5th settlement), ice fishing",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "PolarVeteran" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CoastalNative",
                DisplayName = "Coastal Native",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CoastalFamiliarity" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "LeatherArmour",
                DisplayName = "Leather Armour",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LeatherTanning" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "LeatherCrafting",
                DisplayName = "Leather Crafting",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LeatherTanning" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "CoastalMastery",
                DisplayName = "Coastal Mastery",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "CoastalNative" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Herding",
                DisplayName = "Herding",
                Description = "+50% domestication birth rate",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "CamelDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "CattleDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "GoatDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "HorseDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "PigDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "SheepDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "PlowAnimals",
                DisplayName = "Plow Animals",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "CattleDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "EarlyFarming" },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "HorseDomestication",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Stirrup",
                DisplayName = "Stirrup",
                Description = "Gives: Stirrup",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HorseDomestication" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LeatherCrafting" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "TrackingLevel2",
                DisplayName = "Tracking (Level 2)",
                Description = "Bonus: Tracking +100%",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "PolarMastery",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "TerrainMasteryHilly",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto
                    {
                        PrerequisiteTechnologyCode = "TerrainMasteryPlain",
                        PrerequisiteKind = TechnologyPrerequisiteKind.Optional
                    },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "TrackingLevel1" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "AnimalHusbandry",
                DisplayName = "Animal Husbandry",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Herding" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "SelectiveBreeding1",
                DisplayName = "Selective Breeding 1",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "Herding" }
                ]
            },
            new UpsertTechnologyDto
            {
                Code = "Saddle",
                DisplayName = "Saddle",
                Description = "Gives: Saddle",
                Era = TechnologyEra.Stone,
                DirectedRequired = 2,
                Prerequisites =
                [
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "AnimalHusbandry" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "HorseDomestication" },
                    new UpsertTechnologyPrerequisiteDto { PrerequisiteTechnologyCode = "LeatherCrafting" }
                ]
            }
        ];
    }
}
