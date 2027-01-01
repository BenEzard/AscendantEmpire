using AscendantEmpire.Domain.Enums.Maps;

namespace AscendantEmpire.FrontendContracts.ForceOrders.SplitForce;

/// <summary>
/// The officers of a Command, who have to be shared between the Forces it is split into.
/// </summary>
public interface ISplitOfficers
{
    /// <summary>Oldest first. Empty for a Command of only unled Units.</summary>
    IReadOnlyCollection<ISplitOfficer> Officers { get; }
}

public interface ISplitOfficer
{
    int Id { get; }

    int CommandId { get; }

    /// <summary>The officer this one reports to. Null for the commander.</summary>
    int? SuperiorOfficerId { get; }

    DomainType MovementDomain { get; }

    /// <summary>The rank held, 1 being the most junior.</summary>
    int Level { get; }

    string Title { get; }

    /// <summary>The most troops the officer may lead, or null for no limit.</summary>
    int? MaxSoldiers { get; }

    /// <summary>The troops led directly, and not through a junior officer.</summary>
    IReadOnlyCollection<ISplitOfficerUnit> Units { get; }
}

public interface ISplitOfficerUnit
{
    int UnitInstanceId { get; }

    /// <summary>Counted at full strength.</summary>
    int Troops { get; }
}
