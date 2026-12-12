using AscendantEmpire.Domain.Enums.Settlements;

namespace AscendantEmpire.FrontendContracts.CampaignMaps;

/// <summary>
/// How far along the Settlement a Force is building has got.
/// </summary>
/// <remarks>Build points are on the display scale, converted out of the raw Scale 1,000 representation so the convention stays behind the API.</remarks>
public interface IForceBuildingProgress
{
    int StructureInstanceId { get; }

    SettlementTier Tier { get; }

    decimal BuildPointsProgress { get; }

    decimal BuildPointsRequired { get; }

    /// <summary>
    /// What the Force will add at the end of this Turn, worked out from the Force as it stands now.
    /// </summary>
    decimal BuildPointsPerTurn { get; }

    /// <summary>
    /// How many Turns are left, counting this one.
    /// </summary>
    /// <remarks>Not simply what is left over <see cref="BuildPointsPerTurn"/>: a builder that has spent movement works a part Turn now and full Turns after.</remarks>
    int TurnsToComplete { get; }
}
