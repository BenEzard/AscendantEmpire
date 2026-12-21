using AscendantEmpire.Application.Data;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// The catalogue codes of the population assets the code has to tell apart, and the Civilians asset's id, for the code that raises or counts people.
/// </summary>
internal static class PopulationAssetCodes
{
    public const string CIVILIANS = "Society.Population.MyPeople.Civilians";

    /// <summary>
    /// The prisoners of war a holder keeps as population segments. Its My People counterpart is derived from these, never stored.
    /// </summary>
    public const string PRISONERS_OF_WAR = "Society.ForeignPopulation.Subjugated.PoW";

    /// <summary>
    /// The id of the Civilians asset.
    /// </summary>
    /// <exception cref="InvalidOperationException">The catalogue has not been seeded with it, which game setup already refuses to run without.</exception>
    public static async Task<int> GetCiviliansAssetIdAsync(AscendantEmpireContext context, CancellationToken cancelToken = default)
    {
        int? assetId = await context.Assets
            .Where(asset => asset.Code == CIVILIANS)
            .Select(asset => (int?)asset.Id)
            .SingleOrDefaultAsync(cancelToken);

        return assetId ?? throw new InvalidOperationException($"The asset catalogue holds no \"{CIVILIANS}\" asset.");
    }
}
