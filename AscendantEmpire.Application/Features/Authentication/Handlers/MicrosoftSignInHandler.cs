using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Authentication.Classes;
using AscendantEmpire.Application.Features.Authentication.Services;
using AscendantEmpire.Domain.Entities.Identity;
using AscendantEmpire.Domain.Enums.Authentication;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Authentication.Handlers;

public record MicrosoftSignInRequest(string ProviderKey) : IRequest<ServiceResult<MicrosoftSignInOutcome>>;

internal class MicrosoftSignInHandler(
    ILogger<MicrosoftSignInHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
) : IRequestHandler<MicrosoftSignInRequest, ServiceResult<MicrosoftSignInOutcome>>
{
    public async Task<ServiceResult<MicrosoftSignInOutcome>> Handle(MicrosoftSignInRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        UserExternalLogin? link = await context.UserExternalLogins
            .Include(uel => uel.User)
            .SingleOrDefaultAsync(uel => uel.ProviderType == ExternalLoginProviderType.Microsoft
                && uel.ProviderKey == request.ProviderKey, 
                cancelToken);

        if (link is null)
        {
            logger.LogInformation("Microsoft sign-in: no linked account, so a username is needed.");
            return ServiceResult<MicrosoftSignInOutcome>.Succeed(new MicrosoftSignInOutcome(null));
        }

        if (link.User.InactiveReasonType != InactiveReasonType.Active)
        {
            logger.LogInformation("Microsoft sign-in refused: user {Username} (Id {UserId} is {InactiveReasonType}).", 
                link.User.Username, 
                link.User.Id,
                link.User.InactiveReasonType);

            return ServiceResult<MicrosoftSignInOutcome>.Forbidden(AccountRules.ACCOUNT_UNAVAILABLE_MESSAGE);
        }

        // Read the grants now so the token the API mints carries them; a change made after this point takes effect on the user's next refresh.
        IReadOnlyCollection<PermissionType> permissions = await context.GetUserPermissionsAsync(link.UserId, cancelToken);

        logger.LogInformation("User {Username} (Id {UserId}) logged in.", link.User.Username, link.User.Id);

        return ServiceResult<MicrosoftSignInOutcome>.Succeed(
            new MicrosoftSignInOutcome(new AuthenticatedUser(link.UserId, link.User.Username, permissions)));
    }
}
