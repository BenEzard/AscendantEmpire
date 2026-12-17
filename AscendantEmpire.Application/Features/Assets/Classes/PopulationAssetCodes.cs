using AscendantEmpire.Application.Data;

using Microsoft.EntityFrameworkCore;

namespace AscendantEmpire.Application.Features.Assets.Classes;

/// <summary>
/// The catalogue code of the Civilians asset, and its id, for the code that raises or counts a Player's own people.
/// </summary>
internal static class PopulationAssetCodes
{
    public const string CIVILIANS = "Society.Population.MyPeople.Civilians";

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
