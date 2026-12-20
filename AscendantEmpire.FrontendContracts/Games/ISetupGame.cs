using AscendantEmpire.Domain.Enums.Games;

namespace AscendantEmpire.FrontendContracts.Games;

public interface ISetupGame
{
    int MapId { get; }
    string GameName { get; }
    int NumberOfPlayers { get; }
    /// <summary>Width and height (in tiles) of every BattleMap generated in this game.</summary>
    int BattleMapSize { get; }
    /// <summary>The game's root seed, which battle-map generation and every in-game roll derive from. Null means generate randomly.</summary>
    long? GenerationSeed { get; }

    /// <summary>How much Forage each Player's starting Settler carries. Omit for <see cref="StartingResources.None"/>.</summary>
    StartingResources StartingResources { get; }
}
