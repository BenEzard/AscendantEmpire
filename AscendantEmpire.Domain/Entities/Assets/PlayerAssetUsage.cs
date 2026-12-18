using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Domain.Entities.Assets;

/// <summary>
/// How much of one Asset one Player spent out of their Settlements' stores in one Round.
/// </summary>
/// <remarks>
/// A running total that each expense adds to as it is paid, so it is complete when the Round ends. No row means nothing was used.
/// </remarks>
public sealed class PlayerAssetUsage
{
    public int PlayerId { get; set; }

    public int RoundNumber { get; set; }

    public int AssetId { get; set; }

    /// <summary>
    /// The amount used, stored scaled by <c>ScaledAmount.Scale</c>.
    /// </summary>
    public long UsedQuantity { get; set; }

    public Player Player { get; set; } = null!;

    public Asset Asset { get; set; } = null!;
}
