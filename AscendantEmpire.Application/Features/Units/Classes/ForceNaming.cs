using AscendantEmpire.Domain.Enums.UnitDesigns;

namespace AscendantEmpire.Application.Features.Units.Classes;

/// <summary>
/// Names a Force as its owner sees it, and as every other Player does.
/// </summary>
internal static class ForceNaming
{
    private const string _COMMAND = "Command";
    private const string _UNKNOWN_FORCE = "Unknown Force";

    /// <summary>
    /// The Force's name for its owner: their own name for the Command, or else one taken from the Units in it.
    /// </summary>
    /// <remarks>
    /// Never send this to another Player, because it can be the owner's own name for the Command. Use <see cref="DescribeForOthers"/>.
    /// </remarks>
    /// <param name="unitCount">The Units in the Force with troops left. Anything below two is a single Unit, including a Unit in no Command.</param>
    /// <param name="unitName">The name of the Unit's design, used only when it is the single Unit.</param>
    /// <param name="leadershipModel">How the Unit's organisation tag says it is led. Only an unled Unit has no officers.</param>
    public static string Describe(string? commandName, int unitCount, string unitName, LeadershipModel? leadershipModel)
    {
        if (commandName is not null)
        {
            return commandName;
        }

        if (unitCount > 1)
        {
            return _COMMAND;
        }

        return leadershipModel == LeadershipModel.Unled ? unitName : $"{unitName} {_COMMAND}";
    }

    /// <summary>
    /// The Force's name for any Player who doesn't own it.
    /// </summary>
    /// <param name="factionName">The owner's faction, or null when the Player has not met them.</param>
    public static string DescribeForOthers(string? factionName)
    {
        return factionName is null ? _UNKNOWN_FORCE : $"{factionName} Force";
    }
}
