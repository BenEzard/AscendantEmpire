using AscendantEmpire.Domain.Enums.MapResources;
using AscendantEmpire.Domain.Enums.Modifiers;

namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// One modifier to how fast a Player's Settlements strip the MapResources on their territory, granted by one source, for one extraction method or for all of them.
/// </summary>
/// <remarks>
/// <para>
/// The same shape as <see cref="PlayerLabourModifier"/>, on an <see cref="Enums.MapResources.ExtractionMethod"/>'s strip rate rather than a biome's labour requirement.
/// The rate is never stored: it is derived from the method's base and the modifiers the Player holds, <c>Base + Base × ΣPercentValue + ΣFlatValue</c> floored at 0,
/// so losing a source is just deleting its rows. Tools that speed the work carry positive values.
/// </para>
/// <para>
/// Nothing writes these rows yet. Technology grants for extraction, and the reconcile that turns them into rows here, are still to be built.
/// </para>
/// <para>
/// No navigation properties, the same as <see cref="PlayerLabourModifier"/>: the rows are summed, never walked as an entity graph.
/// </para>
/// </remarks>
public class PlayerExtractionModifier
{
    /// <summary>
    /// Surrogate key.
    /// </summary>
    /// <remarks>
    /// The natural key includes the nullable <see cref="ExtractionMethod"/>, which cannot be part of a primary key. Uniqueness is enforced by the
    /// <c>UX_PlayerExtractionModifier_Player_Source_Method</c> index instead.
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
    /// <see cref="PlayerLabourModifier.SourceId"/>.
    /// </summary>
    public int SourceId { get; set; }

    /// <summary>
    /// The extraction method whose strip rate is modified, or <see langword="null"/> for every method.
    /// </summary>
    public ExtractionMethod? ExtractionMethod { get; set; }

    /// <summary>
    /// Percentage points added to the rate, stored scaled by <c>ScaledPercent.Scale</c> (1,000 = 100 points). Negative to lower it; 0 when this modifier has no flat
    /// part.
    /// </summary>
    public long FlatValue { get; set; }

    /// <summary>
    /// A percentage of the base rate added to it, stored scaled by <c>ScaledPercent.Scale</c> (1,000 = 100%). Negative to lower it; 0 when this modifier has no
    /// percentage part.
    /// </summary>
    public long PercentValue { get; set; }
}
