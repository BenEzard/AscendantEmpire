using AscendantEmpire.BackendContracts.Players.GetPlayers;

namespace AscendantEmpire.Application.Features.Players.Classes;

/// <summary>
/// Shapes a Player for the client.
/// </summary>
public static class GamePlayerExtensions
{
    public static DTGamePlayer ToPresentation(this Player player)
    {
        ArgumentNullException.ThrowIfNull(player);

        return new DTGamePlayer
        {
            PlayerId = player.Id,
            RulerLabel = $"{player.RulerTitle} {player.RulerName} ({player.FactionName})",
            RulerTitle = player.RulerTitle,
            RulerName = player.RulerName,
            RulerGender = player.RulerGender,
            FactionName = player.FactionName,
            FactionColour = player.FactionColour,
            PeopleName = player.PeopleName,
            Demonym = player.Demonym,
            Language = player.Language,
            RulerPortraitPath = player.RulerPortraitPath,
            Status = player.Status
        };
    }
}
