using AscendantEmpire.Domain.Enums.Assets;

namespace AscendantEmpire.BackendContracts.Domestic.SaveEdicts;

/// <summary>
/// A save (PUT) of the calling player's edicts. Every ration named is written; a group left out keeps what it had.
/// </summary>
public record SaveEdictsDto
{
    public required Ration ForceRation { get; init; }

    public required IReadOnlyCollection<SavePopulationRationDto> Populations { get; init; }
}
