using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Settlements;

namespace AscendantEmpire.Domain.Entities.Assets;

/// <summary>
/// How much of one Asset one Settlement produced for its Player in one Round.
/// </summary>
/// <remarks>
/// <para>
/// Recorded against the Settlement that harvested it, wherever in its network the stock was then banked. No row means nothing was produced.
/// </para>
/// <para>
/// Keyed by Round rather than by <c>PlayerTurn</c>, because the harvest runs at the start of the Round, before anybody's Turn has opened.
/// </para>
/// </remarks>
public sealed class PlayerAssetProduction
{
    /// <summary>
    /// The Player who owned the Settlement when it produced this. A later capture does not change it.
    /// </summary>
    public int PlayerId { get; set; }

    public int RoundNumber { get; set; }

    public int AssetId { get; set; }

    public int SettlementId { get; set; }

    /// <summary>
    /// The whole amount produced, including what was lost, stored scaled by <c>ScaledAmount.Scale</c>.
    /// </summary>
    public long ProducedQuantity { get; set; }

    /// <summary>
    /// The part of <see cref="ProducedQuantity"/> that no store had room for, stored scaled by <c>ScaledAmount.Scale</c>.
    /// </summary>
    public long LostQuantity { get; set; }

    public Player Player { get; set; } = null!;

    public Asset Asset { get; set; } = null!;

    public Settlement Settlement { get; set; } = null!;
}
