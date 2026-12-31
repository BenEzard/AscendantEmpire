using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Features.Military.Handlers;
using AscendantEmpire.BackendContracts.Military.GetOrganisationStructure;

using NSubstitute;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Tests;

/// <summary>
/// Organisations for tests that cut Units into formations.
/// </summary>
internal static class TestOrganisations
{
    /// <summary>A mediator that answers for every organisation with formations of 10, 50 and 100.</summary>
    internal static IMediator CreateMediator()
    {
        IMediator mediator = Substitute.For<IMediator>();

        mediator
            .Send(Arg.Any<GetOrganisationStructureRequest>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<OrganisationStructureView>.Succeed(new OrganisationStructureView
            {
                TagId = 1,
                TagCode = "Infantry",
                TagDisplayName = "Infantry",
                MaxTiers = 3,
                RankTitles = [],
                RankMaxSoldiers = [],
                IsDefault = true,
                Tiers =
                [
                    new OrganisationTierView { TierIndex = 1, Name = "Company", NamePlural = null, Multiplier = 10 },
                    new OrganisationTierView { TierIndex = 2, Name = "Platoon", NamePlural = null, Multiplier = 5 },
                    new OrganisationTierView { TierIndex = 3, Name = "Battalion", NamePlural = null, Multiplier = 2 }
                ]
            }));

        return mediator;
    }
}
