using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.FrontendContracts.Games;

namespace AscendantEmpire.BackendContracts.Games.AddGame;

public record class SetupGameDto : ISetupGame
{
    public required int MapId { get; init; }
    public required string GameName { get; init; }
    public required int NumberOfPlayers { get; init; }
    public required int BattleMapSize { get; init; }
    /// <summary>Leave null to have the server generate a random seed.</summary>
    public long? GenerationSeed { get; init; }

    /// <summary>
    /// How much Forage each Player's starting Settler carries.
    /// </summary>
    /// <remarks>Not <c>required</c>: an absent field is the enum's zero, which is <see cref="StartingResources.None"/> - no head start, the same as not asking for one.</remarks>
    public StartingResources StartingResources { get; init; }
}
