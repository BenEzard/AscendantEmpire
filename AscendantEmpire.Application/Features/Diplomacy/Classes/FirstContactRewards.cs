using AscendantEmpire.Domain.Entities.Games;

namespace AscendantEmpire.Application.Features.Diplomacy.Classes;

/// <summary>
/// What two Players learn of each other when they are introduced, and the Diplomacy experience that is worth to each.
/// </summary>
/// <remarks>
/// The experience follows the length of the list, so adding something to learn pays for itself.
/// </remarks>
internal static class FirstContactRewards
{
    internal static readonly IReadOnlyCollection<string> IDENTITY_ITEMS =
    [
        nameof(Player.RulerTitle),
        nameof(Player.RulerName),
        nameof(Player.RulerGender),
        nameof(Player.RulerPortraitPath),
        nameof(Player.FactionName),
        nameof(Player.FactionColour),
        nameof(Player.PeopleName),
        nameof(Player.Demonym),
        nameof(Player.Language)
    ];

    private const int _INITIATOR_POINTS_PER_ITEM = 2;
    private const int _OTHER_POINTS_PER_ITEM = 1;

    /// <summary>
    /// What the Player who made contact earns for each people met.
    /// </summary>
    internal static int InitiatorPoints => IDENTITY_ITEMS.Count * _INITIATOR_POINTS_PER_ITEM;

    /// <summary>
    /// What the Player who was contacted earns.
    /// </summary>
    internal static int OtherPoints => IDENTITY_ITEMS.Count * _OTHER_POINTS_PER_ITEM;
}
