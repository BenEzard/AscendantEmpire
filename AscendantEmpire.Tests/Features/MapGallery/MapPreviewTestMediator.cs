using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Maps.MapGallery.Handlers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace AscendantEmpire.Tests.Features.MapGallery;

/// <summary>
/// Builds a mediator that answers preview requests with the real handler, for tests that construct a <c>MapExportExecutor</c> by hand.
/// </summary>
internal static class MapPreviewTestMediator
{
    internal static IMediator Create(IDbContextFactory<AscendantEmpireContext> dbFactory)
    {
        EnsureCampaignMapPreviewHandler handler = new(dbFactory, new NullLogger<EnsureCampaignMapPreviewHandler>());

        IMediator mediator = Substitute.For<IMediator>();
        mediator.Send(Arg.Any<EnsureCampaignMapPreviewRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => handler.Handle(call.Arg<EnsureCampaignMapPreviewRequest>(), call.Arg<CancellationToken>()));

        return mediator;
    }
}
