namespace AscendantEmpire.Application.Features.Maps.BattleMaps.Classes;

/// <summary>
/// A Player who saw a step on a battle map, and which ends of it they saw. At least one is always true.
/// </summary>
internal readonly record struct BattleStepWitness(int PlayerId, bool SawFrom, bool SawTo);
