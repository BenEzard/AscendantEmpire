using AscendantEmpire.Application.Data;
using AscendantEmpire.Domain.Entities.Units;
using AscendantEmpire.Domain.Enums.Maps;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Battles.Services;

/// <summary>
/// Everything a Battle started on a campaign tile is built from: by a Force stepping onto spotted enemies, or by a Player attacking enemies their Forces already share a tile with.
/// </summary>
public sealed record BattleEngagement
{
    public required int GameId { get; init; }

    /// <summary>
    /// The attacking Units, all of one Player: the Unit that stepped onto the tile, or every Unit of the attacking Player on it.
    /// </summary>
    /// <remarks>
    /// Must be <b>tracked</b> by the context the Battle is commenced on, with any move already staged, because each starting battle tile is written onto them and saved with the rest. May not
    /// be empty.
    /// </remarks>
    public required IReadOnlyCollection<UnitInstance> Attackers { get; init; }

    /// <summary>
    /// Every enemy Unit being attacked, which may belong to more than one Player.
    /// </summary>
    /// <remarks>Tracked for the same reason as <see cref="Attackers"/>. May not be empty, and may not include a Unit of the attacking Player.</remarks>
    public required IReadOnlyCollection<UnitInstance> Defenders { get; init; }

    /// <summary>The campaign map tile the Battle is fought over.</summary>
    public required int CampaignMapTileId { get; init; }

    /// <summary>The direction each attacker stepped onto the tile in, keyed by Unit id, which decides the battle map edge it starts on.</summary>
    public required IReadOnlyDictionary<int, MoveDirection> StepDirectionsByAttackerId { get; init; }

    /// <summary>The campaign Round the Battle begins in.</summary>
    public required int RoundNumber { get; init; }

    /// <summary>The attacker's open Turn, which the engagement starting is recorded against.</summary>
    public required int PlayerTurnId { get; init; }
}

/// <summary>
/// Starts a Battle on a campaign tile: prepares the battle map, gives both sides their deployment areas on it, and commences the engagement.
/// </summary>
/// <remarks>
/// <para>
/// The layer above <see cref="IBattleLifecycleWriter"/>. The writer knows how to record an engagement; this knows what an engagement on a campaign tile needs around it - a battle map to fight
/// on, each Unit's deployment area, and the Battle's name and original tile ownership - so that a caller asks for "attack this tile" and nothing more.
/// </para>
/// <para>
/// Who may attack whom is the caller's decision; see "Spotting and battle" in <c>docs/design/campaign-map/vision.md</c>. What this records is whether each side had spotted any Force of the
/// other when the Battle began (<c>BattleParticipant.HadSightAtCommencement</c>). "Enemy" means any other Player, since there is no alliance model in battle yet.
/// </para>
/// <para>
/// On the battle map itself, every side is given a view of the map (<c>game.PlayerBattleMap</c>), and the attacker - the Player whose Turn it is - is given full vision of it while the defenders
/// start with none. That stands in for the real rule, which gives full vision to a Player whose settled territory (or an ally's) holds the tile, or who has an ambushing Force there.
/// </para>
/// </remarks>
public interface IBattleEngagementService
{
    /// <summary>
    /// Starts a Battle on the engagement's campaign tile, and saves it together with everything the caller has already staged on the context.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Saves.</b> The battle map is generated first, if the tile has never had one; that runs on its own connection and commits on its own, before anything else is written, and a map left
    /// behind by a Battle that then fails to start is simply reused by the next one. Everything else - every side's rows in <c>game.PlayerBattleMap</c> and the attacker's vision of the map, the
    /// attacker's staged move, every Unit's deployment area, the Battle, its roster and the history rows - is saved in one transaction, which this opens when the caller has none and
    /// <see cref="IBattleLifecycleWriter.CommenceAsync"/> joins, so either all of it lands or none of it does.
    /// </para>
    /// <para>
    /// On failure the context should be discarded, exactly as with <see cref="IBattleLifecycleWriter.CommenceAsync"/>.
    /// </para>
    /// </remarks>
    /// <returns>The new Battle's id.</returns>
    Task<ServiceResult<int>> CommenceAsync(AscendantEmpireContext context, BattleEngagement engagement, CancellationToken cancelToken = default);
}
