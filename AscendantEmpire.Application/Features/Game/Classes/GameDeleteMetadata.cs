using System.Text.Json;

namespace AscendantEmpire.Application.Features.Game.Classes;

/// <summary>
/// The <c>MetadataJson</c> bag carried by a <c>DeleteGame</c> background job — which Games the job is to purge.
/// </summary>
/// <remarks>
/// <para>
/// A <c>Processing</c> row has no foreign key to anything, so the targets have to travel as loose JSON. Reading and writing it lives here rather than being
/// spelled out at each end, because the initiating handlers and the executor must agree on the property name exactly and nothing else would catch a
/// mismatch until the job failed at run time.
/// </para>
/// <para>
/// A single-game delete and a delete-all both carry a list, so the executor and the duplicate check have one shape to read.
/// </para>
/// </remarks>
internal static class GameDeleteMetadata
{
    /// <summary>The JSON property the Game ids are stored under.</summary>
    private const string _GAME_IDS_PROPERTY = "gameIds";

    /// <summary>
    /// Builds the <c>MetadataJson</c> value for a delete job targeting <paramref name="gameIds"/>.
    /// </summary>
    public static string Write(IEnumerable<int> gameIds)
    {
        return JsonSerializer.Serialize(new Dictionary<string, int[]> { [_GAME_IDS_PROPERTY] = gameIds.ToArray() });
    }

    /// <summary>
    /// Reads the target Game ids back out of a <c>MetadataJson</c> value.
    /// </summary>
    /// <returns>The Game ids, or null when the metadata is missing, unparseable, or does not carry a non-empty list of them.</returns>
    /// <remarks>
    /// Returns null rather than throwing so callers can decide what a malformed row means. The executor treats it as a job failure; the duplicate check
    /// in the initiating handlers simply skips the row, because a job it cannot read the targets of is not evidence that any game is already being deleted.
    /// </remarks>
    public static IReadOnlyList<int>? TryRead(string? metadataJson)
    {
        if (string.IsNullOrWhiteSpace(metadataJson))
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(metadataJson);

            if (document.RootElement.ValueKind != JsonValueKind.Object
                || document.RootElement.TryGetProperty(_GAME_IDS_PROPERTY, out JsonElement gameIdsElement) == false
                || gameIdsElement.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            List<int> gameIds = [];
            foreach (JsonElement element in gameIdsElement.EnumerateArray())
            {
                if (element.TryGetInt32(out int gameId) == false)
                {
                    return null;
                }

                gameIds.Add(gameId);
            }

            return gameIds.Count > 0 ? gameIds : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
