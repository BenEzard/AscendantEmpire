using AscendantEmpire.Domain.Enums.Games;

namespace AscendantEmpire.Domain.Entities.Games;

/// <summary>
/// The options one game was created with that nothing reads afterwards, held as JSON on <see cref="GameConfiguration.SetupOptions"/>.
/// </summary>
/// <remarks>
/// <para>
/// <b>A value, not an entity.</b> For settings read at setup and barely afterwards. Immutable.</b>
/// </para>
/// </remarks>
public sealed record GameSetupOptions
{
    /// <summary>
    /// How much Forage each Player's starting Settler is carrying when the game opens.
    /// </summary>
    public StartingResources StartingResources { get; init; }
}
