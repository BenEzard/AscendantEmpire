using AscendantEmpire.BackendContracts.CampaignMaps;

namespace AscendantEmpire.Application.Features.Notifications.Classes;

/// <summary>
/// Where a find was made, as its notification describes it.
/// </summary>
/// <param name="NearSettlement">The Player's own Settlement the find is described as near, or null when its coordinates are shown instead.</param>
internal sealed record FindPlace(Coord Tile, string? NearSettlement);
