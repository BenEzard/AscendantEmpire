namespace AscendantEmpire.Domain.Entities.Settlements;

/// <summary>
/// How many new people one Settlement gained at the end of one Round, and where they came from.
/// </summary>
/// <remarks>
/// Written for every Settlement that had a meal that Round, zeros included. No row means it had none, as in the Round it was completed.
/// </remarks>
public sealed class SettlementPopulationChange
{
    public int SettlementId { get; set; }

    public int RoundNumber { get; set; }

    /// <summary>
    /// The people born to the Settlement's own groups.
    /// </summary>
    public int Births { get; set; }

    /// <summary>
    /// The people who joined from outside.
    /// </summary>
    public int Arrivals { get; set; }

    public Settlement Settlement { get; set; } = null!;
}
