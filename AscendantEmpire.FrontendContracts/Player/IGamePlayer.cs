using AscendantEmpire.Domain.Enums.Games;

namespace AscendantEmpire.FrontendContracts.Player;

/// <summary>
/// One player in the game the caller has entered: the caller themselves, or somebody they have met.
/// </summary>
/// <remarks>
/// Holds what two players learn of each other at first contact, so the client can name the owner of a force in an intelligence report, draw a faction in its colour, or introduce them.
/// </remarks>
public interface IGamePlayer
{
    int PlayerId { get; }

    /// <summary>
    /// "Title Name (Faction)", the same shape the Open Game listing uses.
    /// </summary>
    string RulerLabel { get; }

    string RulerTitle { get; }

    string RulerName { get; }

    /// <summary>
    /// The ruler's gender, or null while the player has not defined themselves.
    /// </summary>
    RulerGender? RulerGender { get; }

    string FactionName { get; }

    /// <summary>
    /// What the faction's people are called as a group.
    /// </summary>
    string PeopleName { get; }

    /// <summary>
    /// What one of them is called.
    /// </summary>
    string Demonym { get; }

    string Language { get; }

    /// <summary>
    /// The faction's HTML colour, or null while the player has not picked one.
    /// </summary>
    string? FactionColour { get; }

    /// <summary>
    /// Root-relative path to the ruler's portrait, e.g. "/portraits/07_northern_queen.png".
    /// </summary>
    /// <remarks>
    /// Empty only on a slot predating the column, which the client renders as a fallback glyph.
    /// </remarks>
    string RulerPortraitPath { get; }

    PlayerStatus Status { get; }
}
