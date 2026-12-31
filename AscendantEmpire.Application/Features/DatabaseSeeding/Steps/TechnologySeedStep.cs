using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Technologies.Handlers;
using AscendantEmpire.Domain.Enums.System;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.Steps;

/// <summary>
/// Seeds the <c>technology.Technology</c> catalogue, with its prerequisites and experience mappings.
/// </summary>
/// <remarks>
/// <para>
/// Depends on <see cref="SeedTarget.ExperienceTypes"/> for the experience types the technologies name, on <see cref="SeedTarget.Biomes"/> because a
/// yield modifier grant is rejected unless its biome has a base value for the resource, on <see cref="SeedTarget.Geographies"/> as well because a requirement
/// may name either, on <see cref="SeedTarget.Assets"/> for the Assets an acquisition cost names, on <see cref="SeedTarget.UnitComponents"/> for the
/// components an unlock grant names, and on <see cref="SeedTarget.MapResourceTypes"/> for the types a harvest bonus or an unlock grant names. Most of the
/// catalogue's unlock annotations are still carried as description text. <b>A grant against a new catalogue needs that catalogue added here</b>, or the upsert will
/// reject the whole batch for an unresolvable target.
/// </para>
/// <para>
/// Runs through the same upsert the Entity Setup Tool's editor does, so seeding and hand-editing cannot diverge in how a row is matched or written.
/// </para>
/// </remarks>
internal sealed class TechnologySeedStep : ISeedStep
{
    public SeedTarget Target => SeedTarget.Technologies;

    public SeedTargetGroup Group => SeedTargetGroup.Technology;

    public string DisplayName => "Technologies";

    public string Description => string.Empty;

    public IReadOnlyCollection<SeedTarget> DependsOn =>
    [
        SeedTarget.ExperienceTypes,
        SeedTarget.Biomes,
        SeedTarget.Geographies,
        SeedTarget.Assets,
        SeedTarget.UnitComponents,
        SeedTarget.MapResourceTypes
    ];

    public int SortOrder => 20;

    public int ItemCount => TechnologySeedData.Build().Count;

    public async Task<string> ExecuteAsync(IMediator mediator, CancellationToken cancellationToken)
    {
        var request = new UpsertTechnologiesRequest(TechnologySeedData.Build());

        await SeedStepDispatch.SendAsync(mediator, "technologies", request, cancellationToken);

        return $"{ItemCount} technolog(ies)";
    }
}
