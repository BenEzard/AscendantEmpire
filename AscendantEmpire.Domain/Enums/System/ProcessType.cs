namespace AscendantEmpire.Domain.Enums.System;

public enum ProcessType
{
    /// <summary>
    /// Export the gallery map to a file.
    /// </summary>
    ExportGalleryMap = 1,

    /// <summary>
    /// Generate the Campaign Map using the selected properties.
    /// </summary>
    GenerateCampaignMap = 2,

    /// <summary>
    /// No longer queued, because previews are rendered when viewed. Kept so that existing Processing rows still read back.
    /// </summary>
    RenderCampaignMapPreview = 3,

    /// <summary>
    /// Import a gallery map from a previously exported zip file.
    /// </summary>
    ImportGalleryMap = 4,

    /// <summary>
    /// Export selected parts of the unit-design catalogue (components and/or templates) to a zip file.
    /// </summary>
    ExportCatalogue = 5,

    /// <summary>
    /// Import a unit-design catalogue from a previously exported zip file.
    /// </summary>
    ImportCatalogue = 6,

    /// <summary>
    /// Seed the database with its initial reference/catalogue values (biomes, geographies, tag types, etc.).
    /// </summary>
    SeedDatabase = 7,

    /// <summary>
    /// Permanently delete one or more Games and every row scoped to them (players, maps, units, orders, battles, turn queues and per-player design state).
    /// </summary>
    /// <remarks>
    /// Runs in the background because nothing cascades — every game-scoped foreign key is mapped <c>NoAction</c>, so the purge is a long ordered
    /// sequence of bulk deletes across roughly thirty tables, and a fully played game's campaign map alone runs to hundreds of thousands of rows.
    /// </remarks>
    DeleteGame = 8,

    /// <summary>
    /// Permanently delete a gallery map: its tiles, MapResource placements, start positions, index row and preview images.
    /// </summary>
    /// <remarks>Games made from the map are untouched, since setup copies everything a game needs onto the game.</remarks>
    DeleteGalleryMap = 9
}
