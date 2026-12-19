using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.DatabaseSeeding.SeedData;
using AscendantEmpire.Application.Features.Settlements.Handlers;
using AscendantEmpire.Domain.Enums.System;

namespace AscendantEmpire.Application.Features.DatabaseSeeding.Steps;

/// <summary>
/// Seeds the <c>settlement.Building</c> catalogue — the kinds of building a Settlement can hold.
/// </summary>
/// <remarks>
/// Stands alone while every seeded building grants only general storage. One granting storage for a class would have to depend on <see cref="SeedTarget.StorageClasses"/>.
/// </remarks>
internal sealed class BuildingSeedStep : ISeedStep
{
    public SeedTarget Target => SeedTarget.Buildings;

    public SeedTargetGroup Group => SeedTargetGroup.Settlements;

    public string DisplayName => "Buildings";

    public string Description => "The kinds of building a settlement can hold, and the storage they grant.";

    public IReadOnlyCollection<SeedTarget> DependsOn => [];

    public int SortOrder => 10;

    public int ItemCount => BuildingSeedData.Build().Count;

    public async Task<string> ExecuteAsync(IMediator mediator, CancellationToken cancellationToken)
    {
        var request = new UpsertBuildingsRequest(BuildingSeedData.Build());

        await SeedStepDispatch.SendAsync(mediator, "buildings", request, cancellationToken);

        return $"{ItemCount} building(s)";
    }
}
