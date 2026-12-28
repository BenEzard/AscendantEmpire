using AscendantEmpire.Domain.Entities.Assets;
using AscendantEmpire.Domain.Entities.Battles;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;
using AscendantEmpire.Domain.Entities.UnitDesigns;
using AscendantEmpire.Domain.Enums.Battle;

namespace AscendantEmpire.Domain.Entities.Units;

/// <summary>
/// One fielded Unit — a body of soldiers built from a single <see cref="UnitTemplate"/>, standing on one tile.
/// </summary>
/// <remarks>
/// <para>
/// The "Instance" suffix distinguishes the fielded thing from the <see cref="UnitTemplate"/> it was built from; both are Units in the design
/// vocabulary and only one of them exists on a map. A Command — two or more Units under a shared command structure — is the sibling concept and
/// takes no suffix, having no template to be distinguished from.
/// </para>
/// <para>
/// A Unit and a Command are collectively a <b>Force</b>, which is a category rather than a type: see
/// <c>docs/work-in-progress/unit-command-terminology.md</c>.
/// </para>
/// </remarks>
public class UnitInstance
{
    public int Id { get; set; }

    public int GameId { get; set; }
    public int PlayerId { get; set; }

    /// <summary>
    /// The campaign map tile the Unit is standing on.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>init</c> rather than <c>set</c>, on purpose. A Unit is placed on a tile when it is created, and after that it only ever moves through <c>IForceLifecycleWriter</c>, which records the
    /// move in <see cref="MovementHistory"/> as part of the same save. An init-only setter turns a second writer into a compile error, instead of a move that silently never reaches anybody's
    /// intelligence.
    /// </para>
    /// <para>
    /// It guards the ordinary path rather than every path. The writer itself reaches the property through the change tracker, and so could anything else; a bulk <c>ExecuteUpdateAsync</c> or a
    /// new Unit added straight to the context would get past it too. Those stay conventions rather than compile errors.
    /// </para>
    /// </remarks>
    public int CampaignMapTileId { get; init; }

    /// <summary>
    /// The player's own name for this Unit, or null when it has not been named.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The Battle this Unit is in, or null when it is not in one.
    /// </summary>
    /// <remarks>
    /// This is what says a Unit is in battle. One with no <see cref="BattleMapTileId"/> is waiting to be deployed.
    /// </remarks>
    public int? BattleId { get; set; }

    /// <summary>
    /// The battle map tile the Unit stands on, or null when it is not in a Battle or has not been deployed in it.
    /// </summary>
    public int? BattleMapTileId { get; set; }

    /// <summary>
    /// Where on the battle map this Unit may be deployed in its Battle, or null when it has not been in one since areas were first saved.
    /// </summary>
    public BattleDeploymentArea? DeploymentArea { get; set; }

    /// <summary>
    /// Which group of its divided Command this Unit fights in, or null when it is with the rest of the Command.
    /// </summary>
    /// <remarks>
    /// Units of one Command with the same number form one group, and null counts as a group too. It lasts only for the Battle, and never changes the Command itself.
    /// </remarks>
    public int? BattleGroupNumber { get; set; }

    /// <summary>
    /// The <see cref="UnitTemplate"/> this Unit was created from. Runtime reads (map image, movement points,
    /// combat stats) come from the template's 1:1 <see cref="CompiledUnitTemplate"/> snapshot.
    /// </summary>
    public int UnitTemplateId { get; set; }

    /// <summary>
    /// The number of individual soldiers this Unit was created with.
    /// </summary>
    public int InitialStrength { get; set; }

    /// <summary>
    /// The number of individual soldiers in this Unit who are currently wounded.
    /// </summary>
    public int InjuredCount { get; set; }

    /// <summary>
    /// The number of individual soldiers in this Unit who are currently unwounded.
    /// </summary>
    public int HealthyCount { get; set; }

    /// <summary>
    /// The people asset - Civilians, Slaves, Interned or P.o.W. - this Unit's individuals are drawn from.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A Unit is always exactly one cohort: one status, one nationality, one control Round. Its own people are therefore columns here rather than
    /// <c>PopulationSegment</c> rows, and a Unit is only ever raised from a single segment. What it carries in its cargo bank is segments like anyone else's.
    /// </para>
    /// <para>
    /// These three are what let people keep their status and their clock while a Force moves them between settlements.
    /// </para>
    /// </remarks>
    public int PopulationAssetId { get; set; }

    /// <summary>
    /// The Player whose people this Unit's individuals are, which is not necessarily the Player who owns the Unit.
    /// </summary>
    public int NationalityPlayerId { get; set; }

    /// <summary>
    /// The Round the owner took control of this Unit's individuals, or null when they are civilians. See <c>PopulationSegment.ControlledSinceRound</c>.
    /// </summary>
    public int? ControlledSinceRound { get; set; }

    /// <summary>
    /// How many campaign-map Movement Points (MP) this Unit has remaining for the current Turn.
    /// </summary>
    /// <remarks>
    /// Stored as a raw fixed-point integer using the Scale 1,000 convention of <c>ScaledAmount</c> — a stored value of 1,000 represents 1.0 MP.
    /// This matches <c>CompiledUnitTemplate.CampaignMovementPoints</c>, the per-Turn allowance it is replenished from, so the two can be compared
    /// directly rather than converting between representations at every call site.
    /// <para>
    /// May legitimately sit <b>above</b> that allowance, because unspent movement is carried into the next Turn and added on top of it, and may sit
    /// <b>below zero</b>, because a Unit holding any movement at all may enter a tile and pays its whole cost. Neither is an error state — see
    /// <c>MovementReplenishment</c> for the rule that reconciles both.
    /// </para>
    /// </remarks>
    public long CampaignMovementRemaining { get; set; }

    /// <summary>
    /// How many battle-map Movement Points (MP) this Unit has remaining in its current Battle.
    /// </summary>
    /// <remarks>
    /// The same raw Scale 1,000 convention as <see cref="CampaignMovementRemaining"/>, matching <c>CompiledUnitTemplate.BattlefieldMovementPoints</c>.
    /// Held apart from the campaign figure because the two are spent on different maps against different costs, and a Unit drawn into a Battle still
    /// holds the campaign movement it will need once the Battle releases it.
    /// <para>
    /// Granted when the Unit is fielded, and restored in full by <c>ReplenishBattleMovement</c> as each battle Round opens. Unlike campaign movement, nothing carries over.
    /// </para>
    /// </remarks>
    public long BattleMovementRemaining { get; set; }

    /// <summary>
    /// The Campaign Round in which this Unit was last granted its campaign movement allowance. Zero means it never has been.
    /// </summary>
    /// <remarks>
    /// The idempotency stamp for the start-of-Turn replenishment. A Player takes exactly one Turn per Campaign Round, so (Unit, Round) is the grant
    /// key: the process only touches Units whose stamp is strictly below the Round being opened, and stamps every Unit it grants.
    /// <para>
    /// This is load-bearing rather than defensive, because replenishment is <b>not</b> naturally idempotent. A second run within one Round sees a
    /// leftover at or above the allowance, banks nothing, and so silently destroys the carry the first run just granted.
    /// </para>
    /// <para>
    /// Deliberately campaign-qualified. Battle Round numbers restart with each Battle, so the battle equivalent is held on the Battle itself, as <c>Battle.MovementReplenishedOnRound</c>.
    /// </para>
    /// </remarks>
    public int CampaignMovementReplenishedOnRound { get; set; }

    /// <summary>
    /// What <see cref="CampaignMovementRemaining"/> held when this Unit's current or last Turn opened, raw at Scale 1,000.
    /// </summary>
    /// <remarks>
    /// Compared with <see cref="CampaignMovementRemaining"/> to tell whether the Unit took no actions in that Turn: every action spends movement, including
    /// the ones that never leave the tile, such as building a Settlement or taking resources. Written by the start-of-Turn replenishment and by every path
    /// that creates a Unit. See <c>ForceActivity</c>.
    /// </remarks>
    public long CampaignMovementAtTurnStart { get; set; }

    /// <summary>
    /// The <see cref="Units.Command"/> this Unit serves under, or null when it is operating alone.
    /// </summary>
    /// <remarks>
    /// Null is the ordinary case, not an exceptional one: forming a Command costs an officer from a deliberately scarce pool, so most Units are
    /// never in one. Units sharing a tile with a null <c>CommandId</c> are a "unit stack" — together by circumstance rather than under one
    /// commander — and get none of a Command's shared vision or bonuses.
    /// </remarks>
    public int? CommandId { get; set; }

    /// <summary>
    /// The Structure this Unit is building, or null when it is not building anything.
    /// </summary>
    /// <remarks>
    /// A Unit with this set is a builder: it stays on the tile, takes no orders and is left off the needs-orders list until the Structure is finished, when it becomes the
    /// Settlement's population and is removed. A Structure has at most one builder, and one with none makes no progress.
    /// </remarks>
    public int? BuildingStructureInstanceId { get; set; }

    /// <summary>
    /// The Settlement this Unit was recruited in, or null when it was not recruited in one, as the starting Units were not.
    /// </summary>
    /// <remarks>
    /// Stays the same when the Settlement changes hands. A Unit split from another takes its home.
    /// </remarks>
    public int? HomeSettlementId { get; set; }

    public GameIndex Game { get; set; } = null!;
    public Player Player { get; set; } = null!;
    public UnitTemplate UnitTemplate { get; set; } = null!;
    public Asset PopulationAsset { get; set; } = null!;
    public Player Nationality { get; set; } = null!;
    public CampaignMap CampaignMap { get; set; } = null!;
    public Command? Command { get; set; }
    public StructureInstance? BuildingStructureInstance { get; set; }
    public Settlement? HomeSettlement { get; set; }
    public Battle? Battle { get; set; }
    public virtual ICollection<ForceOrder> Orders { get; set; } = [];
}
