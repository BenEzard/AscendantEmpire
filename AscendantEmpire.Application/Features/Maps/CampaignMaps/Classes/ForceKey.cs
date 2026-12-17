using AscendantEmpire.Domain.Enums;

namespace AscendantEmpire.Application.Features.Maps.CampaignMaps.Classes;

/// <summary>
/// A Force as one thing: a Command, or a Unit in no Command.
/// </summary>
/// <remarks>
/// What is spotted or hidden is the Force, so a Unit under a Command is always asked about through its Command. See "What is spotted" in
/// <c>docs/superpowers/specs/2026-12-18-cm-80-spotting-design.md</c>.
/// </remarks>
/// <param name="Kind"><see cref="RecordType.Unit"/> or <see cref="RecordType.Command"/>.</param>
internal readonly record struct ForceKey(RecordType Kind, int Id)
{
    internal static ForceKey Of(int unitInstanceId, int? commandId)
    {
        return commandId is int id ? new ForceKey(RecordType.Command, id) : new ForceKey(RecordType.Unit, unitInstanceId);
    }
}
