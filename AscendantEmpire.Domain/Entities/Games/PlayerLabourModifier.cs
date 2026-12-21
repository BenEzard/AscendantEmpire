using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.Domain.Enums.Modifiers;

namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// One modifier to the workers a Player needs to fully work a territory tile, granted by one source, for one biome or for all of them.
/// </summary>
/// <remarks>
/// <para>
/// The same shape as <see cref="PlayerYieldModifier"/>, on the biome's <c>LabourRequirement</c> rather than a yield. The requirement is never stored: it is derived from
/// the biome's base and the modifiers the Player holds, <c>Base + Base × ΣPercentValue + ΣFlatValue</c> floored at 1, so losing a source is just deleting its rows.
/// A penalty raises the requirement; technology that eases the work carries negative values.
/// </para>
/// <para>
/// Nothing writes these rows yet. Technology grants for labour, and the reconcile that turns them into rows here, are still to be built.
/// </para>
/// <para>
/// No navigation properties, the same as <see cref="PlayerYieldModifier"/>: the rows are summed, never walked as an entity graph.
/// </para>
/// </remarks>
public class PlayerLabourModifier
{
    /// <summary>
    /// Surrogate key.
    /// </summary>
    /// <remarks>
    /// The natural key includes the nullable <see cref="BiomeTypeId"/>, which cannot be part of a primary key. Uniqueness is enforced by the
    /// <c>UX_PlayerLabourModifier_Player_Source_Biome</c> index instead.
    /// </remarks>
    public int Id { get; set; }

    /// <summary>
    /// The Game the Player belongs to, carried so the game delete can purge these rows directly.
    /// </summary>
    public int GameId { get; set; }

    public int PlayerId { get; set; }

    public ModifierSourceType SourceType { get; set; }

    /// <summary>
    /// The particular Technology, Specialist or Department that granted this modifier, according to <see cref="SourceType"/>. Not a foreign key, as on
    /// <see cref="PlayerYieldModifier.SourceId"/>.
    /// </summary>
    public int SourceId { get; set; }

    /// <summary>
    /// The biome whose labour requirement is modified, or <see langword="null"/> for every biome.
    /// </summary>
    public BiomeType? BiomeTypeId { get; set; }

    /// <summary>
    /// Workers added to the requirement, stored scaled by <c>ScaledAmount.Scale</c> (1,000). Negative to lower it; 0 when this modifier has no flat part.
    /// </summary>
    public long FlatValue { get; set; }

    /// <summary>
    /// A percentage of the base requirement added to it, stored scaled by <c>ScaledPercent.Scale</c> (1,000 = 100%). Negative to lower it; 0 when this modifier
    /// has no percentage part.
    /// </summary>
    public long PercentValue { get; set; }
}
