namespace AscendantEmpire.Domain.Enums.Maps;

/// <summary>
/// The material resources a campaign tile's biome provides, which are never depleted.
/// </summary>
/// <remarks>
/// The counterpart to <see cref="SustenanceResource"/>, and deliberately a separate enum: a sustenance value depletes into <c>CampaignMapDepletion</c> and regrows,
/// and a material value does neither, so a Settlement takes the same amount every Round indefinitely. The values match <see cref="TileResource"/>'s material members,
/// so a material casts onto the resource its yield modifiers name. See the Biome section of <c>docs/design/campaign-map/tiles.md</c>.
/// </remarks>
public enum MaterialResource
{
    Wood = 5,
    Stone = 6,
    Bone = 7
}
