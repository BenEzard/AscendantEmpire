using AscendantEmpire.Domain.Enums.MapResources;

namespace AscendantEmpire.Application.Features.Maps.MapResources.Classes;

/// <summary>
/// One modifier to how fast patches are stripped, or the sum of several with the same target.
/// </summary>
/// <param name="Method">The extraction method it applies to, or <see langword="null"/> for every method.</param>
/// <param name="FlatValue">Percentage points, scaled by <c>ScaledPercent.Scale</c>.</param>
/// <param name="PercentValue">Scaled by <c>ScaledPercent.Scale</c>.</param>
internal sealed record ExtractionModifier(ExtractionMethod? Method, long FlatValue, long PercentValue);
