using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.Application.Features.Domestic.Classes;

/// <summary>
/// What each ration does to work and to births, per thousand, as <see cref="RationEffects"/> applies it.
/// </summary>
internal sealed record RationEffectValues(IReadOnlyDictionary<Ration, int> ProductivityPerThousand, IReadOnlyDictionary<Ration, int> FertilityPerThousand)
{
    /// <summary>The figures the game plays with.</summary>
    public static RationEffectValues Default { get; } = new(
        ProductivityPerThousand: new Dictionary<Ration, int>
        {
            [Ration.Quarter] = 400,
            [Ration.Half] = 700,
            [Ration.ThreeQuarters] = 900,
            [Ration.Full] = 1_000,
            [Ration.Generous] = 1_050
        },
        FertilityPerThousand: new Dictionary<Ration, int>
        {
            [Ration.Quarter] = 0,
            [Ration.Half] = 250,
            [Ration.ThreeQuarters] = 600,
            [Ration.Full] = 1_000,
            [Ration.Generous] = 1_000
        });
}
