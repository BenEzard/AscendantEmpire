using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Enums.Settlements;

using System.ComponentModel.DataAnnotations.Schema;

namespace AscendantEmpire.Domain.Entities.Settlements;

/// <summary>
/// One tile of a Settlement's expansion order, numbered in the order it is worked, or excluded from being worked at all.
/// </summary>
/// <remarks>
/// <para>
/// <b>The order never implies ownership.</b> Which tiles a Settlement owns is <see cref="CampaignMap.OwnedBySettlementId"/> alone, so a row whose tile has since been
/// lost is left out when the order is read rather than being cleaned up by every ownership write.
/// </para>
/// <para>
/// <b>This is the per-Settlement, per-tile seam.</b> Allocating civilians to tiles, described in "Who does the work" in <c>docs/design/settlements.md</c>, extends
/// this row rather than adding a table of its own.
/// </para>
/// </remarks>
public class SettlementExpansionTile
{
    public int Id { get; set; }

    public int SettlementId { get; set; }

    public int CampaignMapId { get; set; }

    /// <summary>Where the tile falls in the order, from 1, or <see langword="null"/> for an Excluded tile. The Settlement's own tile is always 1.</summary>
    public int? ExpansionOrder { get; set; }

    /// <summary>Who chose the tile. The Settlement's own tile is always Player.</summary>
    public SettlementTileSelection Selection { get; set; } = SettlementTileSelection.Player;

    public SettlementExpansionStatus Status { get; set; }

    [ForeignKey("SettlementId")]
    public Settlement Settlement { get; set; } = null!;

    [ForeignKey("CampaignMapId")]
    public CampaignMap CampaignMap { get; set; } = null!;
}
