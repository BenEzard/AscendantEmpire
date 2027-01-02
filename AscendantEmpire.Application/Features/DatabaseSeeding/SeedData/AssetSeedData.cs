using AscendantEmpire.Application.Features.Assets.Classes;
using AscendantEmpire.BackendContracts.Assets;
using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;

/// <summary>
/// The initial <c>assets</c> schema catalogue applied by the database seed: the meta-categories, categories, groups and Assets a Player's economy draws on.
/// </summary>
/// <remarks>
/// <para>
/// Matched by code, so re-running the seed renames or re-orders a row rather than duplicating it, and never removes one added by hand. Codes are spelled out
/// explicitly at the meta-category, category and group levels because everything below them derives its own code from that prefix - pinning them.
/// </para>
/// <para>
/// Assets mostly leave <c>Code</c> unset and let the upsert derive it from the parent's code and their DisplayName. A graded Asset cannot: every grade of
/// it shares one DisplayName, so all three would derive the same code. Those spell theirs out with the grade suffixed.
/// </para>
/// <para>
/// <b>Icon paths are frontend <c>public</c> URLs, not bundled assets.</b> A path here is written straight to the database and rendered as an
/// <c>&lt;img src&gt;</c>, so it must be root-relative with forward slashes and the file must live under <c>AscendantEmpireUI/public/resources/</c>.
/// </para>
/// <para>
/// <c>StorageScope</c> is left at <c>SettlementBank</c> for everything tangible and stated only where it differs: the two Experience Assets are
/// <c>Player</c>, Civilians and the subjugated people are <c>PopulationBank</c>, and our people held by others and the Forces services are <c>Derived</c>.
/// See <see cref="AssetStorageScope"/> for why that belongs on the catalogue row rather than on the bank.
/// </para>
/// <para>
/// <c>StorageClassCode</c> is stated on every Asset, because there is no default to fall back on - and a class spans the hierarchy freely rather than
/// following it. The storage yard covers two categories and four groups; the fuel dump takes four rows out of the middle of a flat one. See
/// <see cref="StorageClassSeedData"/> for what each class is for.
/// </para>
/// </remarks>
internal static class AssetSeedData
{
    /// <summary>
    /// Every grade a graded Asset is stocked in, in the order the tickers show them.
    /// </summary>
    private static readonly AssetGrade[] _GRADED_RESOURCE_GRADES = [AssetGrade.Low, AssetGrade.Medium, AssetGrade.High];

    /// <summary>
    /// The population artwork, shared by the own-people and foreign-people Assets that mean the same thing.
    /// </summary>
    private const string _CIVILIAN_ICON = "/resources/other/civilian.svg";
    private const string _SLAVE_ICON = "/resources/other/slave.svg";
    private const string _INTERNED_ICON = "/resources/other/interned.svg";
    private const string _PRISONER_OF_WAR_ICON = "/resources/other/prisoner-of-war.svg";

    /// <summary>
    /// The ammunition Assets a weapon component names as the kinds it accepts.
    /// </summary>
    /// <remarks>
    /// Spelled out rather than derived, unlike the Assets around them: <c>UnitComponentSeedData</c> names these by code, so letting a DisplayName tidy-up
    /// re-key one would break the weapon that fires it.
    /// </remarks>
    public const string SLING_SHOT = "Weapons.Ammunition.SlingShot";
    public const string ARROWS = "Weapons.Ammunition.Arrows";
    public const string BULLETS = "Weapons.Ammunition.Bullets";
    public const string ARTILLERY_ROUNDS = "Weapons.Ammunition.ArtilleryRounds";

    /// <summary>
    /// Generic Rock, spelled out because <c>UnitComponentSeedData</c> names it by code as what Throwing Stones fires.
    /// </summary>
    public const string GENERIC_ROCK = "ConstructionMaterials.Stone.RawRock.GenericRock";

    /// <summary>
    /// The Basket, spelled out because <c>TechnologySeedData</c> grants it by code.
    /// </summary>
    public const string BASKET = "ConsumerGoods.ConsumerGoods.Basket";

    /// <summary>
    /// A herd animal's live Asset and its meat, spelled out because the herd's MapResourceType seed and the hunting technology granting the meat name them by code.
    /// </summary>
    /// <remarks>
    /// Meats are kept apart for food variety, but close kin share one: horses and donkeys both yield <see cref="EQUINE_MEAT"/>, ibex and goats
    /// <see cref="GOAT_MEAT"/>, every bovine <see cref="BEEF"/>, every bird <see cref="POULTRY"/>, and every megafauna <see cref="BIG_GAME_MEAT"/>. See
    /// <c>docs/design/campaign-map/animals.md</c>.
    /// </remarks>
    public const string CAMEL = "Livestock.Livestock.Camel";
    public const string CAMEL_MEAT = "Foodstuffs.Meat.CamelMeat";
    public const string HORSE = "Livestock.Livestock.Horse";
    public const string DONKEY = "Livestock.Livestock.Donkey";
    public const string EQUINE_MEAT = "Foodstuffs.Meat.EquineMeat";
    public const string SHEEP = "Livestock.Livestock.Sheep";
    public const string MUTTON = "Foodstuffs.Meat.Mutton";
    public const string PIG = "Livestock.Livestock.Pig";
    public const string PORK = "Foodstuffs.Meat.Pork";
    public const string GOAT_MEAT = "Foodstuffs.Meat.GoatMeat";
    public const string WATER_BUFFALO = "Livestock.Livestock.WaterBuffalo";
    public const string BEEF = "Foodstuffs.Meat.Beef";
    public const string ELEPHANT = "Livestock.Livestock.Elephant";
    public const string BIG_GAME_MEAT = "Foodstuffs.Meat.BigGameMeat";
    public const string REINDEER = "Livestock.Livestock.Reindeer";
    public const string VENISON = "Foodstuffs.Meat.Venison";
    public const string ANTLER = "RawMaterials.RawMaterials.Antler";
    public const string DOG = "Livestock.Livestock.Dog";
    public const string CANINE_MEAT = "Foodstuffs.Meat.CanineMeat";
    public const string FURS = "RawMaterials.RawMaterials.Furs";
    public const string CHICKEN = "Livestock.Livestock.Chicken";
    public const string POULTRY = "Foodstuffs.Meat.Poultry";

    /// <summary>
    /// What birds give besides their meat, spelled out because <c>TechnologySeedData</c> grants them by code.
    /// </summary>
    /// <remarks>
    /// Nothing yields <see cref="EGGS"/> yet: they are produce, which waits on RS-97.
    /// </remarks>
    public const string EGGS = "Foodstuffs.Meat.Eggs";
    public const string FEATHERS = "RawMaterials.RawMaterials.Feathers";

    /// <summary>
    /// The artwork for the three armed services. One per service, and used once each, unlike the population icons above.
    /// </summary>
    private const string _ARMY_ICON = "/resources/other/army.svg";
    private const string _AIRFORCE_ICON = "/resources/other/airforce.svg";
    private const string _NAVY_ICON = "/resources/other/navy.svg";

    /// <summary>
    /// The Carrying Weight bands every Asset is priced into, raw <c>ScaledAmount</c> units.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two anchors fix the scale. A provision weighs 1, because one quantity of a foodstuff is one individual's nutrition for one Turn, and a body's base
    /// Carrying Capacity is 3 per individual - so an unequipped individual carries three Turns' food. A log at 30 is the ten individuals to a log the design
    /// calls for.
    /// </para>
    /// <para>
    /// Bands rather than a figure invented per row, so the catalogue stays comparable as it grows. Nothing may weigh more than
    /// <see cref="_MASSIVE_CARRYING_WEIGHT"/>: twenty bearers to one item is the heaviest thing the game should contain, and anything above it could never be
    /// lifted by a Force small enough to be interesting.
    /// </para>
    /// </remarks>
    private const long _PROVISION_CARRYING_WEIGHT = 1_000;
    private const long _LIGHT_CARRYING_WEIGHT = 2_000;
    private const long _TOOL_CARRYING_WEIGHT = 8_000;
    private const long _HEAVY_CARRYING_WEIGHT = 15_000;
    private const long _BULK_CARRYING_WEIGHT = 30_000;
    private const long _MASSIVE_CARRYING_WEIGHT = 60_000;

    /// <summary>
    /// Builds the whole catalogue: meta-categories, their categories and groups, and every Asset within them.
    /// </summary>
    public static IReadOnlyCollection<UpsertAssetMetaCategoryDto> Build()
    {
        return
        [
            BuildConstructionMaterials(),
            BuildWeapons(),
            BuildRawMaterials(),
            BuildFoodstuffs(),
            BuildLivestock(),
            BuildConsumerGoods(),
            BuildSociety()
        ];
    }

    private static UpsertAssetMetaCategoryDto BuildConstructionMaterials()
    {
        return new UpsertAssetMetaCategoryDto
        {
            Code = "ConstructionMaterials",
            DisplayName = "Construction Materials",
            IconPath = "/resources/wood/oak-log_40px.png",
            Categories =
            [
                new UpsertAssetCategoryDto
                {
                    Code = "ConstructionMaterials.Wood",
                    DisplayName = "Wood",
                    CategoryType = AssetCategoryType.GroupedAssets,
                    Groups =
                    [
                        new UpsertAssetGroupDto
                        {
                            Code = "ConstructionMaterials.Wood.Logs",
                            DisplayName = "Logs",
                            Assets =
                            [
                                new UpsertAssetDto
                                {
                                    DisplayName = "Oak Log",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/oak-log_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A dense, slow-grown hardwood felled from ancient oak forests. Renowned for its strength and resistance to rot.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Generic Log",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/pine-log_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Logs of mixed or unspecified timber.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Cedar Log",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/cedar-log_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A fragrant, lightweight softwood prized for its natural resistance to insects and moisture.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Ash Log",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/ash-log_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A flexible, tough hardwood cut from ash groves.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Ebony Log",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/ebony-log_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "An exceptionally rare and heavy tropical hardwood.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Bamboo",
                                    CarryingWeight = _TOOL_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/bamboo_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A fast-regenerating grass used as a versatile construction material.",
                                    IsNaturallyOccurring = true
                                }
                            ]
                        },
                        new UpsertAssetGroupDto
                        {
                            Code = "ConstructionMaterials.Wood.Planks",
                            DisplayName = "Planks",
                            Assets =
                            [
                                new UpsertAssetDto
                                {
                                    DisplayName = "Oak Plank",
                                    CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/oak-plank_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Milled from prime oak logs, these planks provide reliable structural integrity for buildings, warships, and siege equipment."
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Generic Plank",
                                    CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/pine-plank_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Planks cut from common-grade timber. Adequate for everyday construction needs."
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Cedar Plank",
                                    CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/cedar-plank_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Planks milled from cedar logs. Lightweight and aromatic, they are popular for lining storage facilities and crafting furniture."
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Ash Plank",
                                    CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/ash-plank_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Planks produced from ash logs. Used in the production of tool handles, weapon shafts, and lightweight vehicle components."
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Ebony Plank",
                                    CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                                    IconPath = "/resources/wood/ebony-plank_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Finely milled planks of ebony. Sought after by master craftsmen for decorative inlays, fine furniture, and prestigious buildings."
                                }
                            ]
                        }
                    ]
                },
                new UpsertAssetCategoryDto
                {
                    Code = "ConstructionMaterials.Stone",
                    DisplayName = "Stone",
                    CategoryType = AssetCategoryType.GroupedAssets,
                    Groups =
                    [
                        new UpsertAssetGroupDto
                        {
                            Code = "ConstructionMaterials.Stone.RawRock",
                            DisplayName = "Raw Rock",
                            Assets =
                            [
                                new UpsertAssetDto
                                {
                                    DisplayName = "Limestone",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A sedimentary rock abundant throughout the empire. Limestone is the foundation of basic construction and is crushed to produce mortar and quicklime.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Sandstone",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/stone/sandstone-rocks_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A soft, workable stone gathered from arid regions. Easier to cut than granite, sandstone is commonly used in desert architecture.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Granite",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "An exceptionally hard igneous rock quarried from mountain deposits. Granite resists weathering and is ideal for fortifications and public monuments.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Flint",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A fine-grained sedimentary rock that fractures with a sharp edge. Flint is used in early toolmaking, fire-starting, and as a cheap cutting material.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Obsidian",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/stone/obsidian-pile_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Volcanic glass formed from rapidly cooled lava. Obsidian is razor-sharp when fractured and is prized for specialist blades and ritual objects.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Slate",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/stone/slate-pile_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A fine-grained metamorphic rock that cleaves into thin sheets. Slate is the material of choice for roofing tiles and writing tablets.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Marble",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/stone/marble-pile_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Raw marble extracted from prized quarries. Highly sought after for prestige architecture, sculptures, and civic monuments.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Basalt",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "A dense volcanic rock with superior hardness. Basalt is prized for road paving, millstones, and heavy defensive structures.",
                                    IsNaturallyOccurring = true
                                },
                                new UpsertAssetDto
                                {
                                    Code = GENERIC_ROCK,
                                    DisplayName = "Generic Rock",
                                    CarryingWeight = _BULK_CARRYING_WEIGHT,
                                    IconPath = "/resources/stone/generic-rock-pile_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Rough, unprocessed stone quarried from surface deposits. Used as bulk fill, rubble, and a basic ingredient in early-stage construction.",
                                    IsNaturallyOccurring = true
                                }
                            ]
                        },
                        new UpsertAssetGroupDto
                        {
                            Code = "ConstructionMaterials.Stone.Bricks",
                            DisplayName = "Bricks",
                            Assets =
                            [
                                new UpsertAssetDto
                                {
                                    DisplayName = "Sandstone Block",
                                    CarryingWeight = _MASSIVE_CARRYING_WEIGHT,
                                    IconPath = "/resources/stone/sandstone-block_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Dressed sandstone blocks shaped for construction. Widely used in the southern provinces for walls, temples, and public buildings."
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Marble Block",
                                    CarryingWeight = _MASSIVE_CARRYING_WEIGHT,
                                    IconPath = "/resources/stone/marble-block_40px.png",
                                    StorageClassCode = StorageClassSeedData.STORAGE_YARD,
                                    Description = "Cut and dressed marble blocks, ready for use in grand construction projects. A symbol of wealth and refined taste."
                                }
                            ]
                        }
                    ]
                }
            ]
        };
    }

    private static UpsertAssetMetaCategoryDto BuildWeapons()
    {
        return new UpsertAssetMetaCategoryDto
        {
            Code = "Weapons",
            DisplayName = "Weapons",
            IconPath = "/resources/unit-design/weapons/melee/stone-axe_40px.png",
            Categories =
            [
                new UpsertAssetCategoryDto
                {
                    Code = "Weapons.MeleeWeapons",
                    DisplayName = "Melee Weapons",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        .. GradedAsset(
                            categoryCode: "Weapons.MeleeWeapons",
                            codeStem: "BoneKnife",
                            displayName: "Bone Knife",
                            iconPath: "/resources/unit-design/weapons/melee/bone-knife_40px.png",
                            description: "A knife worked from bone, treated and shaped to hold an edge. Cheap to produce and easy to replace, and surprisingly effective for such a primitive material."),
                        .. GradedAsset(
                            categoryCode: "Weapons.MeleeWeapons",
                            codeStem: "WoodClub",
                            displayName: "Wood Club",
                            iconPath: "/resources/unit-design/weapons/melee/wood-club_40px.png",
                            description: "A bludgeoning weapon cut from dense hardwood, weighted towards the striking head. One of the oldest weapons known, and still a staple of poorly-equipped forces."),
                        .. GradedAsset(
                            categoryCode: "Weapons.MeleeWeapons",
                            codeStem: "TwoPieceWoodSpear",
                            displayName: "Two-Piece Wood Spear",
                            iconPath: "/resources/unit-design/weapons/melee/two-piece-wood-spear_40px.png",
                            description: "A thrusting weapon assembled from two shaped wooden shafts. The modular design allows easy transport and field repair, and it is reliable in formation combat."),
                        .. GradedAsset(
                            categoryCode: "Weapons.MeleeWeapons",
                            codeStem: "StoneAxe",
                            displayName: "Stone Axe",
                            iconPath: "/resources/unit-design/weapons/melee/stone-axe_40px.png",
                            description: "A heavy chopping weapon with a stone head bound to a wooden haft. Predates metalworking and is still found wherever iron is scarce."),
                        .. GradedAsset(
                            categoryCode: "Weapons.MeleeWeapons",
                            codeStem: "MedievalSword",
                            displayName: "Medieval Sword",
                            iconPath: "/resources/unit-design/weapons/melee/medieval-sword_40px.png",
                            description: "A straight-bladed cutting and thrusting weapon of sophisticated design. Requires skilled smiths and quality materials, marking it a step above primitive arms.")
                    ]
                },
                new UpsertAssetCategoryDto
                {
                    Code = "Weapons.Ammunition",
                    DisplayName = "Ammunition",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        Ammunition(
                            code: SLING_SHOT,
                            displayName: "Sling Shot",
                            description: "Smooth stones or cast lead shaped to fly true from a sling. Cheap enough to gather from a riverbed, and lethal in a trained hand.",
                            carryingWeight: _LIGHT_CARRYING_WEIGHT),
                        Ammunition(
                            code: ARROWS,
                            displayName: "Arrows",
                            description: "Fletched shafts tipped with stone, bone or iron. Made in quantity by hand, and the staple of every archer until firearms displaced the bow.",
                            carryingWeight: _LIGHT_CARRYING_WEIGHT),
                        Ammunition(
                            code: BULLETS,
                            displayName: "Bullets",
                            description: "Cased rounds for a rifled barrel, propellant and projectile in one. Needs metalworking and chemistry a primitive economy cannot manage.",
                            carryingWeight: _LIGHT_CARRYING_WEIGHT),
                        Ammunition(
                            code: ARTILLERY_ROUNDS,
                            displayName: "Artillery Rounds",
                            description: "Heavy shells fired well beyond the gunner's sight. Bulky to move and expensive to make, which is what makes an artillery train worth raiding.",
                            carryingWeight: _BULK_CARRYING_WEIGHT)
                    ]
                }
            ]
        };
    }

    /// <summary>
    /// One ungraded ammunition Asset. No icon: there is no ammunition artwork yet, and the UI draws its own glyph for an Asset without one.
    /// </summary>
    private static UpsertAssetDto Ammunition(string code, string displayName, string description, long carryingWeight)
    {
        return new UpsertAssetDto
        {
            Code = code,
            DisplayName = displayName,
            StorageClassCode = StorageClassSeedData.ARMOURY,
            Description = description,
            IsGradedAsset = false,
            CarryingWeight = carryingWeight
        };
    }

    // ---------------------------------------------------------------------------------------------------------------------------------------------------
    // Raw Materials
    // ---------------------------------------------------------------------------------------------------------------------------------------------------

    private static UpsertAssetMetaCategoryDto BuildRawMaterials()
    {
        return new UpsertAssetMetaCategoryDto
        {
            Code = "RawMaterials",
            DisplayName = "Raw Materials",
            IconPath = "/resources/other/fishbone.svg",
            Categories =
            [
                new UpsertAssetCategoryDto
                {
                    Code = "RawMaterials.RawMaterials",
                    DisplayName = "Raw Materials",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            DisplayName = "Bone",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            IconPath = "/resources/other/fishbone.svg",
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Bones collected from slaughterhouses and hunting camps. Processed into tools, needles, fertiliser, and animal glue.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Ivory",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Tusks taken from elephants. Dense and fine-grained, carved into ornaments, seals and inlay, and prized in trade.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Fodder",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            IconPath = "/resources/other/high-grass.svg",
                            StorageClassCode = StorageClassSeedData.GRANARY,
                            Description = "Dried grasses, hay, and grain husks used to sustain livestock and working animals. A steady supply is essential for any mounted force or agricultural operation.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Ochre",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "A naturally occurring iron oxide pigment. Ochre is used in dyes, paints, and pottery glazes throughout the empire.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Chalk",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "A soft white limestone used as a writing material, in agriculture to neutralise acidic soils, and as a base for certain pigments.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Clay",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Raw earthen material gathered from riverbeds and mineral deposits. Clay is the primary ingredient in pottery, bricks, and ceramic tiles.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Salt",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "A vital mineral harvested from salt flats and coastal evaporation pools. Salt is essential for food preservation, leather tanning, and chemical processes.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Sulfur",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "A yellow mineral collected from volcanic vents and mineral springs. Sulfur is a key ingredient in gunpowder, medicinal compounds, and fumigation.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Pitch",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.FUEL_DUMP,
                            Description = "A thick, dark tar extracted from pine trees or coal deposits. Pitch waterproofs ships and barrels, seals building joints, and fuels incendiary weapons."
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Flax",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "A fibrous plant cultivated for its stems and seeds. Flax is processed into linen cloth, rope, and linseed oil.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Resin",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.FUEL_DUMP,
                            Description = "Sticky sap harvested from conifer trees. Resin is used in varnishes, adhesives, medicines, and as a flux in metalworking.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Tar",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.FUEL_DUMP,
                            Description = "A dense, viscous liquid derived from the destructive distillation of wood or coal. Tar preserves timber, waterproofs hulls, and serves as a base for road surfaces."
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Leather",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Cured animal hides processed into a durable and flexible material. Leather is indispensable for armour, harnesses, footwear, and bookbinding."
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Hides",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Raw, uncured animal skins awaiting processing. Hides are the primary input for the leather-working industry.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = ANTLER,
                            DisplayName = "Antler",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Branching antlers taken from deer. Tougher and springier than bone, antler is worked into picks, harpoons, combs and tool handles.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = FURS,
                            DisplayName = "Furs",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            IconPath = "/resources/consumer-goods/hide_40px.png",
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Thick winter pelts taken with the hair on. Furs line cloaks and bedding against the cold, and are prized by traders far from where they were caught.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = FEATHERS,
                            DisplayName = "Feathers",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            IconPath = "/resources/consumer-goods/feather_40px.png",
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Plumes and flight feathers plucked from birds. Feathers fletch arrows and adorn headdresses and ceremonial dress.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Tallow",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.FUEL_DUMP,
                            Description = "Animal fat rendered from slaughtered livestock. Tallow is used in candle-making, soap production, and as a lubricant for machinery and weapons."
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Incense",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            IconPath = "/resources/luxuries/incense_40px.png",
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Aromatic resin obtained from trees and plants. Incense is used in religious ceremonies and as a fragrant additive to various goods.",
                            IsNaturallyOccurring = true
                        }
                    ]
                }
            ]
        };
    }

    private static UpsertAssetMetaCategoryDto BuildFoodstuffs()
    {
        return new UpsertAssetMetaCategoryDto
        {
            Code = "Foodstuffs",
            DisplayName = "Foodstuffs",

            // Shares the Fodder artwork rather than carrying one of its own - the closest thing in the set to "something edible gathered off the land".
            // Food artwork can be dropped in later without disturbing anything below it.
            IconPath = "/resources/other/high-grass.svg",
            Categories =
            [
                new UpsertAssetCategoryDto
                {
                    Code = "Foodstuffs.Meat",
                    DisplayName = "Meat",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            DisplayName = "Hunt",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "The flesh of hunted land animals.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Fish",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/fish_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Freshwater and sea fish.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Shellfish",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/crab_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Mussels, clams, oysters and crabs prised off the tideline.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = CAMEL_MEAT,
                            DisplayName = "Camel Meat",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Lean, dark meat butchered from a camel brought down in the scrub or the open desert.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = EQUINE_MEAT,
                            DisplayName = "Equine Meat",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Lean, sweetish meat butchered from wild horses and asses run down on the plain or in the dry scrub.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = MUTTON,
                            DisplayName = "Mutton",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Fatty, strong-flavoured meat butchered from a wild sheep taken on the pasture.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = PORK,
                            DisplayName = "Pork",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Rich, fatty meat butchered from a wild boar brought to bay in the woods.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = GOAT_MEAT,
                            DisplayName = "Goat Meat",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Lean, gamy meat butchered from wild goats stalked across the crags.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = BEEF,
                            DisplayName = "Beef",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Rich, red meat butchered from the wild cattle of the plains and forests, bison and their kin.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = BIG_GAME_MEAT,
                            DisplayName = "Big Game Meat",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Coarse, dark meat butchered from the great beasts, an elephant or its like, brought down by a hunting party, enough to feed a camp for days.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = VENISON,
                            DisplayName = "Venison",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Dark, lean meat from deer, antelope and reindeer, run down in the open or stalked among the trees.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = CANINE_MEAT,
                            DisplayName = "Canine Meat",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/meat-02_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Lean, strong-tasting meat from wolves and dogs, eaten in hard winters and, among some peoples, by choice.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = POULTRY,
                            DisplayName = "Poultry",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/poultry_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Tender meat from birds of every kind, whether taken wild or raised in the yard.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = EGGS,
                            DisplayName = "Eggs",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/egg_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Birds' eggs, gathered from the nest. Rich and filling, and good eating at any meal.",
                            IsNaturallyOccurring = true
                        }
                    ]
                },
                new UpsertAssetCategoryDto
                {
                    Code = "Foodstuffs.PlantFoods",
                    DisplayName = "Plant Foods",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            DisplayName = "Forage",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/apple_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Whatever a Biome itself puts within reach of a forager - generic forage.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Berries",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            IconPath = "/resources/food/berries_40px.png",
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Hedgerow and scrubland berries stripped from the bush.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Mushrooms",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.LARDER,
                            Description = "Fungi gathered from damp woodland and pasture.",
                            IsNaturallyOccurring = true
                        },
                    ]
                },
                new UpsertAssetCategoryDto
                {
                    Code = "Foodstuffs.Staples",
                    DisplayName = "Staples",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            DisplayName = "Wild Grains",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.GRANARY,
                            Description = "Seed heads beaten from wild stands of emmer, barley and rice.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Nuts",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.GRANARY,
                            Description = "Acorns, hazelnuts, walnuts and pine nuts gathered at the autumn fall.",
                            IsNaturallyOccurring = true
                        }
                    ]
                },
                new UpsertAssetCategoryDto
                {
                    Code = "Foodstuffs.SpecialFoods",
                    DisplayName = "Special Foods",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            DisplayName = "Honey",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Comb raided from wild hives in hollow trees and cliff faces.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Chilli Peppers",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Chilli peppers gathered from the wild. Spicy and pungent, they add heat to any dish.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Wild Herbs",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Aromatic and medicinal plants cut where they grow.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Poisons",
                            CarryingWeight = _PROVISION_CARRYING_WEIGHT,
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "Toxic substances derived from plants, animals, or minerals.",
                            IsNaturallyOccurring = true
                        },
                    ]
                }
            ]
        };
    }

    /// <summary>
    /// Live animals, kept in pens rather than stores. Nothing yields them yet: the herds they come from are hunted for meat until RS-89 adds Capture.
    /// </summary>
    private static UpsertAssetMetaCategoryDto BuildLivestock()
    {
        return new UpsertAssetMetaCategoryDto
        {
            Code = "Livestock",
            DisplayName = "Livestock",
            IconPath = "/resources/animals/camel_40px.png",
            Categories =
            [
                new UpsertAssetCategoryDto
                {
                    Code = "Livestock.Livestock",
                    DisplayName = "Livestock",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            Code = CAMEL,
                            DisplayName = "Camel",
                            CarryingWeight = _BULK_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/camel_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A hardy beast of the dry country that goes days without water. Bred for milk, wool and hides, and as a mount and pack animal for the desert crossings.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = HORSE,
                            DisplayName = "Horse",
                            CarryingWeight = _BULK_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/horse1_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A swift grazer of the open plains. Bred for riding, draught and the pack train, and the making of any mounted force.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = SHEEP,
                            DisplayName = "Sheep",
                            CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/sheep_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A hardy flock animal of the grasslands. Bred for wool, milk and meat, and quick to multiply under a shepherd's care.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = PIG,
                            DisplayName = "Pig",
                            CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/boar_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A stout forager of the woodland that thrives on scraps and mast. Bred for meat, fat and hides, and quick to fill a sty.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = REINDEER,
                            DisplayName = "Reindeer",
                            CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/reindeer_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A hardy deer of the frozen north, herded rather than tamed. Kept for milk, meat and hides, and to draw sleds and carry packs across the snow.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = DOG,
                            DisplayName = "Dog",
                            CarryingWeight = _TOOL_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/wolf_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A loyal companion raised from wolf stock. Bred to hunt, to guard the flock and the settlement, and to fight at its master's side.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = CHICKEN,
                            DisplayName = "Chicken",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/chicken_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A small, busy fowl of jungle stock that lives on scraps and grain. Bred for eggs, meat and feathers, and quick to fill a yard.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = WATER_BUFFALO,
                            DisplayName = "Water Buffalo",
                            CarryingWeight = _BULK_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/water-buffalo_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A powerful beast of the wet lowlands, at home in mud and water. Bred for milk, meat and hides, and to draw the plough through the rice paddies.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = ELEPHANT,
                            DisplayName = "Elephant",
                            CarryingWeight = _MASSIVE_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/elephant_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "The great beast of the savanna and the jungle. Tamed for heavy labour, hauling timber and stone, and as a towering mount of war.",
                            IsNaturallyOccurring = true
                        },
                        new UpsertAssetDto
                        {
                            Code = DONKEY,
                            DisplayName = "Donkey",
                            CarryingWeight = _HEAVY_CARRYING_WEIGHT,
                            IconPath = "/resources/animals/donkey_40px.png",
                            StorageClassCode = StorageClassSeedData.PENS,
                            Description = "A patient, sure-footed beast of the dry country. Bred for the pack train, the plough and the mill, and content on the poorest grazing.",
                            IsNaturallyOccurring = true
                        }
                    ]
                }
            ]
        };
    }

    private static UpsertAssetMetaCategoryDto BuildConsumerGoods()
    {
        return new UpsertAssetMetaCategoryDto
        {
            Code = "ConsumerGoods",
            DisplayName = "Consumer Goods",
            IconPath = "/resources/consumer-goods/basket_40px.png",
            Categories =
            [
                new UpsertAssetCategoryDto
                {
                    Code = "ConsumerGoods.ConsumerGoods",
                    DisplayName = "Consumer Goods",
                    CategoryType = AssetCategoryType.StandaloneAssets,
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            Code = BASKET,
                            DisplayName = "Basket",
                            CarryingWeight = _LIGHT_CARRYING_WEIGHT,
                            IconPath = "/resources/consumer-goods/basket_40px.png",
                            StorageClassCode = StorageClassSeedData.SUNDRIES,
                            Description = "A sturdy container woven from grasses and reeds. Baskets are used to gather, carry and store the goods of everyday life."
                        }
                    ]
                }
            ]
        };
    }

    // ---------------------------------------------------------------------------------------------------------------------------------------------------
    // Society
    // ---------------------------------------------------------------------------------------------------------------------------------------------------

    private static UpsertAssetMetaCategoryDto BuildSociety()
    {
        return new UpsertAssetMetaCategoryDto
        {
            Code = "Society",
            DisplayName = "Society",

            // The toolbar button for the whole meta-category. It shares the Civilians icon rather than having one of its own, which is the closest
            // thing to "a people" in the set.
            IconPath = _CIVILIAN_ICON,
            Categories =
            [
                new UpsertAssetCategoryDto
                {
                    Code = "Society.Experience",
                    DisplayName = "Experience",
                    CategoryType = AssetCategoryType.StandaloneAssets,

                    // Both are held per Player for the whole game rather than in any settlement's bank, and the figures behind them already exist:
                    // PlayerResearchState.UnspentDirectedPoints and UnspentDiffusionPoints, plus PlayerUnusedExperience for the typed-per-kind remainder.
                    // Giving either a balance row would make a second source of truth for one number, with the research pipeline writing the one the panel
                    // is not reading.
                    Assets =
                    [
                        new UpsertAssetDto
                        {
                            // Pinned, because the code would otherwise follow the display name and the research readers look it up by code.
                            Code = PlayerStoreAssetCodes.TECHNOLOGY_EXPERIENCE,
                            DisplayName = "Research",
                            IconPath = "/resources/other/bubbling-flask.svg",
                            StorageClassCode = StorageClassSeedData.INTANGIBLE,
                            Description = "",
                            StorageScope = AssetStorageScope.Player
                        },
                        new UpsertAssetDto
                        {
                            DisplayName = "Culture",
                            IconPath = "/resources/other/lyre.svg",
                            StorageClassCode = StorageClassSeedData.INTANGIBLE,
                            Description = "",
                            StorageScope = AssetStorageScope.Player
                        },
                    ]
                },
                new UpsertAssetCategoryDto
                {
                    Code = "Society.Population",
                    DisplayName = "My Population",
                    CategoryType = AssetCategoryType.GroupedAssets,
                    Groups =
                    [
                        new UpsertAssetGroupDto
                        {
                            Code = "Society.Population.MyPeople",
                            DisplayName = "My People",

                            // Civilians are held as population segments in our banks. The rest are our people held in another Player's banks as that
                            // Player's subjugated segments, so they are derived from those by nationality rather than stored a second time.
                            Assets =
                            [
                                new UpsertAssetDto
                                {
                                    DisplayName = "Civilians",
                                    IconPath = _CIVILIAN_ICON,
                                    StorageClassCode = StorageClassSeedData.PEOPLE,
                                    Description = "Civilians in our Faction",
                                    StorageScope = AssetStorageScope.PopulationBank
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Slaves",
                                    IconPath = _SLAVE_ICON,
                                    StorageClassCode = StorageClassSeedData.PEOPLE,
                                    Description = "Our people held as slaves",
                                    StorageScope = AssetStorageScope.Derived
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Interned",
                                    IconPath = _INTERNED_ICON,
                                    StorageClassCode = StorageClassSeedData.PEOPLE,
                                    Description = "Our people interned in camps",
                                    StorageScope = AssetStorageScope.Derived
                                },
                                new UpsertAssetDto
                                {
                                    // Spelled out rather than derived: ToProperCode would turn the display name into "PrisonersOfWar", and the starter
                                    // assets a new game is given name this one "PoW". Game setup refuses to run without it.
                                    Code = "Society.Population.MyPeople.PoW",
                                    DisplayName = "Prisoners of War",
                                    IconPath = _PRISONER_OF_WAR_ICON,
                                    StorageClassCode = StorageClassSeedData.PEOPLE,
                                    Description = "Our forces rotting as Prisoners of War",
                                    StorageScope = AssetStorageScope.Derived
                                },
                            ]
                        },
                        new UpsertAssetGroupDto
                        {
                            Code = "Society.Population.Forces",
                            DisplayName = "Forces",

                            // Counted off the force rosters, which already know who is serving where.
                            Assets =
                            [
                                new UpsertAssetDto
                                {
                                    DisplayName = "Army",
                                    IconPath = _ARMY_ICON,
                                    StorageClassCode = StorageClassSeedData.INTANGIBLE,
                                    Description = "Members of this people serving under arms on land.",
                                    StorageScope = AssetStorageScope.Derived
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Airforce",
                                    IconPath = _AIRFORCE_ICON,
                                    StorageClassCode = StorageClassSeedData.INTANGIBLE,
                                    Description = "Members of this people serving in the air.",
                                    StorageScope = AssetStorageScope.Derived
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Navy",
                                    IconPath = _NAVY_ICON,
                                    StorageClassCode = StorageClassSeedData.INTANGIBLE,
                                    Description = "Members of this people serving at sea.",
                                    StorageScope = AssetStorageScope.Derived
                                },
                            ]
                        },
                    ]
                },
                new UpsertAssetCategoryDto
                {
                    Code = "Society.ForeignPopulation",
                    DisplayName = "Enemies",
                    CategoryType = AssetCategoryType.GroupedAssets,

                    // The category is shown under its own name; its groups are the templates the per-player columns are stamped from, each labelled
                    // with that Player's people name rather than the group's own - see the banner above AssetSubjectScope, and the projection in
                    // GetPlayerAssetsHandler.
                    SubjectScope = AssetSubjectScope.PerOtherPlayer,
                    Groups =
                    [
                        new UpsertAssetGroupDto
                        {
                            Code = "Society.ForeignPopulation.Subjugated",
                            DisplayName = "Subjugated",

                            // Held as population segments in my banks, always of another Player's people: nobody can subjugate their own. Each is also
                            // that Player's My People figure of the same name, read by nationality.
                            Assets =
                            [
                                new UpsertAssetDto
                                {
                                    DisplayName = "Slaves",
                                    IconPath = _SLAVE_ICON,
                                    StorageClassCode = StorageClassSeedData.PEOPLE,
                                    Description = "People we have enslaved",
                                    StorageScope = AssetStorageScope.PopulationBank
                                },
                                new UpsertAssetDto
                                {
                                    DisplayName = "Interned",
                                    IconPath = _INTERNED_ICON,
                                    StorageClassCode = StorageClassSeedData.PEOPLE,
                                    Description = "Civilians we have interned",
                                    StorageScope = AssetStorageScope.PopulationBank
                                },
                                new UpsertAssetDto
                                {
                                    // Spelled out for the same reason as its counterpart under My People.
                                    Code = "Society.ForeignPopulation.Subjugated.PoW",
                                    DisplayName = "Prisoners of War",
                                    IconPath = _PRISONER_OF_WAR_ICON,
                                    StorageClassCode = StorageClassSeedData.PEOPLE,
                                    Description = "Enemy combatants kept as Prisoners of War",
                                    StorageScope = AssetStorageScope.PopulationBank
                                },
                            ]
                        },
                    ]
                },
            ]
        };
    }

    /// <summary>
    /// Expands one graded Asset into the row per grade the catalogue stocks it in.
    /// </summary>
    /// <remarks>
    /// Every grade shares the DisplayName, the icon and the description - the grade is a quality of the same thing, not a different thing - so the code is what
    /// tells them apart and has to be spelled out rather than derived.
    /// </remarks>
    /// <param name="codeStem">The Asset's own ProperCase code segment, e.g. "BoneKnife". The grade is appended to it.</param>
    private static IEnumerable<UpsertAssetDto> GradedAsset(
        string categoryCode,
        string codeStem,
        string displayName,
        string iconPath,
        string description)
    {
        // The armoury is hardcoded because every graded Asset in the catalogue is a weapon. A graded Asset of some other class would need the code passed in.
        return _GRADED_RESOURCE_GRADES.Select(grade => new UpsertAssetDto
        {
            Code = $"{categoryCode}.{codeStem}.{grade}",
            DisplayName = displayName,
            IconPath = iconPath,
            StorageClassCode = StorageClassSeedData.ARMOURY,
            Description = description,
            IsGradedAsset = true,
            AssetGrade = grade,

            // Every grade weighs the same: a grade is a quality of the same thing, not a different thing.
            CarryingWeight = _TOOL_CARRYING_WEIGHT
        });
    }
}
