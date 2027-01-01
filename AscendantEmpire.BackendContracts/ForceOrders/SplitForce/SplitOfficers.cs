using AscendantEmpire.Domain.Enums.Maps;
using AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

namespace AscendantEmpire.BackendContracts.ForceOrders.SplitForce;

public record SplitOfficers : ISplitOfficers
{
    public required IReadOnlyCollection<ISplitOfficer> Officers { get; init; }
}

public record SplitOfficer : ISplitOfficer
{
    public required int Id { get; init; }
    public required int CommandId { get; init; }
    public required int? SuperiorOfficerId { get; init; }
    public required DomainType MovementDomain { get; init; }
    public required int Level { get; init; }
    public required string Title { get; init; }
    public required int? MaxSoldiers { get; init; }
    public required IReadOnlyCollection<ISplitOfficerUnit> Units { get; init; }
}

public record SplitOfficerUnit : ISplitOfficerUnit
{
    public required int UnitInstanceId { get; init; }
    public required int Troops { get; init; }
}
