using AscendantEmpire.Domain.Enums.Games;
using AscendantEmpire.FrontendContracts.Player;

namespace AscendantEmpire.Application.Features.Players.Classes;

/// <inheritdoc cref="IGamePlayer" />
public class DTGamePlayer : IGamePlayer
{
    public required int PlayerId { get; set; }
    public required string RulerLabel { get; set; }
    public required string RulerTitle { get; set; }
    public required string RulerName { get; set; }
    public RulerGender? RulerGender { get; set; }
    public required string FactionName { get; set; }
    public string? FactionColour { get; set; }
    public required string PeopleName { get; set; }
    public required string Demonym { get; set; }
    public required string Language { get; set; }
    public required string RulerPortraitPath { get; set; }
    public required PlayerStatus Status { get; set; }
}
