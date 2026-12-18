using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Domain.Entities.Assets;

/// <summary>
/// How much of one Asset one Player held across all their Settlements as one Round ended.
/// </summary>
/// <remarks>
/// <para>
/// Taken once for every Player at the end of the Round, so a Settlement captured during somebody else's Turn shows up as a jump. No row means none was held.
/// </para>
/// <para>
/// What Forces are carrying is in neither figure, because cargo is not part of the empire's stock until it is deposited.
/// </para>
/// </remarks>
public sealed class PlayerAssetRoundTotal
{
    public int PlayerId { get; set; }

    public int RoundNumber { get; set; }

    public int AssetId { get; set; }

    /// <summary>
    /// Everything held, strategic reserves included, stored scaled by <c>ScaledAmount.Scale</c>.
    /// </summary>
    public long GrandTotalQuantity { get; set; }

    /// <summary>
    /// What is held outside strategic reserves, which is what the Player can spend, stored scaled by <c>ScaledAmount.Scale</c>.
    /// </summary>
    public long TotalWithoutReservesQuantity { get; set; }

    public Player Player { get; set; } = null!;

    public Asset Asset { get; set; } = null!;
}
