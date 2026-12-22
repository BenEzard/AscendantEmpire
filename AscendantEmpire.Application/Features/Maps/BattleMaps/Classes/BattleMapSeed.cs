using System.Text.Json;

namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

/// <summary>
/// Works out the seed that every Battle Map of a game is generated from.
/// </summary>
internal static class BattleMapSeed
{
    private const string _SEED_PROPERTY = "seed";

    /// <summary>
    /// Combines the campaign map's own seed with the game's, so that both the map and the game shape the land.
    /// </summary>
    /// <remarks>
    /// Only a generated campaign map has a seed. One drawn by hand has none, and then the game's seed decides alone.
    /// </remarks>
    /// <param name="propertiesJson">The <c>PropertiesJson</c> of the gallery map the game was made from.</param>
    /// <param name="generationSeed">The game's generation seed.</param>
    internal static long Combine(string? propertiesJson, long generationSeed)
    {
        return ReadTemplateSeed(propertiesJson) ^ generationSeed;
    }

    private static long ReadTemplateSeed(string? propertiesJson)
    {
        if (string.IsNullOrWhiteSpace(propertiesJson))
        {
            return 0;
        }

        try
        {
            Dictionary<string, string>? properties = JsonSerializer.Deserialize<Dictionary<string, string>>(propertiesJson);

            return long.TryParse(properties?.GetValueOrDefault(_SEED_PROPERTY), out long seed) ? seed : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }
}
