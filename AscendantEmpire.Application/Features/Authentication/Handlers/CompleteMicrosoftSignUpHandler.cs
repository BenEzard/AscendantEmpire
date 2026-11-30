
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Authentication.Classes;
using AscendantEmpire.Application.Features.Authentication.Services;
using AscendantEmpire.Domain.Entities.Identity;
using AscendantEmpire.Domain.Enums.Authentication;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Authentication.Handlers;

/// <summary>
/// Creates a password-less account for a Microsoft identity that has no link yet, under the username the Player chose.
/// </summary>
public record CompleteMicrosoftSignUpRequest(string ProviderKey, string Username, string? Email) : IRequest<ServiceResult<AuthenticatedUser>>;

internal class CompleteMicrosoftSignUpRequestValidator : Validator<CompleteMicrosoftSignUpRequest>
{
    public CompleteMicrosoftSignUpRequestValidator()
    {
        RuleFor(x => x.ProviderKey).NotEmpty().WithMessage("Provider key is required.");

        RuleFor(x => x.Username).ValidUsername();

        RuleFor(x => x.Email).ValidOptionalEmail().When(x => string.IsNullOrWhiteSpace(x.Email) == false);
    }
}

/// <summary>
/// The second step of a first Microsoft sign-in: once <see cref="MicrosoftSignInHandler"/> has reported that an identity has no account, this creates one 
/// and links it.
/// </summary>
/// <remarks>
/// <para>The account is created with no password, the default Player permissions and a link to the Microsoft identity</para>
/// <para><see cref="CompleteMicrosoftSignUpRequest.ProviderKey"/> is the <c>{tid}/{oid}</c> pair from an access token the API has already validated, 
/// never a value the client chooses.</para>
/// <para>Idempotent, and all done in one save, so a failure leaves no clean up.</para>
/// </remarks>
internal class CompleteMicrosoftSignUpHandler(
    ILogger<CompleteMicrosoftSignUpHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory
    ) : IRequestHandler<CompleteMicrosoftSignUpRequest, ServiceResult<AuthenticatedUser>>
{
    private const string _USERNAME_TAKEN_MESSAGE = "That username is already taken.";

    public async Task<ServiceResult<AuthenticatedUser>> Handle(CompleteMicrosoftSignUpRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        ServiceResult<AuthenticatedUser>? linkedResult = await SignInLinkedUserAsync(context, request.ProviderKey, cancelToken);

        if (linkedResult is not null)
        {
            return linkedResult;
        }

        string username = request.Username.Trim();

        if (await context.IsUsernameTakenAsync(username, cancelToken))
        {
            logger.LogInformation("Microsoft sign-up rejected: username {Username} is already taken.", username);
            return ServiceResult<AuthenticatedUser>.Conflict(_USERNAME_TAKEN_MESSAGE);
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;

        User user = new()
        {
            Username = username,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            CreatedAt = now,
            InactiveReasonType = InactiveReasonType.Active
        };

        context.Users.Add(user);

        // The user has no id until the save; the navigations tell EF which rows belong to it.
        foreach (PermissionType permission in AccountRules.DefaultPermissions)
        {
            context.UserPermissions.Add(new UserPermission { UserId = user.Id, User = user, Permission = permission, GrantedAt = now });
        }

        context.UserExternalLogins.Add(new UserExternalLogin
        {
            UserId = user.Id,
            User = user,
            ProviderType = ExternalLoginProviderType.Microsoft,
            ProviderKey = request.ProviderKey,
            CreatedAt = now
        });

        try
        {
            await context.SaveChangesAsync(cancelToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent request won: either it linked the identity first, or it took the username.
            // The failed context is unusable, so look again in a fresh one.
            await using AscendantEmpireContext retryContext = await dbFactory.CreateDbContextAsync(cancelToken);

            ServiceResult<AuthenticatedUser>? raceResult = await SignInLinkedUserAsync(retryContext, request.ProviderKey, cancelToken);
            
            if (raceResult is not null)
            {
                return raceResult;
            }

            if (await retryContext.IsUsernameTakenAsync(username, cancelToken))
            {
                logger.LogInformation("Microsoft sign-up rejected: username {Username} was taken by a concurrent request.", username);
                return ServiceResult<AuthenticatedUser>.Conflict(_USERNAME_TAKEN_MESSAGE);
            }

            throw;
        }

        logger.LogInformation("Created user {Username} (Id {UserId}) from a Microsoft sign-in.", user.Username, user.Id);

        return ServiceResult<AuthenticatedUser>.Created(new AuthenticatedUser(user.Id, user.Username, AccountRules.DefaultPermissions));
    }

    /// <summary>
    /// Signs in the user already linked to <paramref name="providerKey"/>, refuses them when inactive, or returns null when the identity has no link.
    /// </summary>
    private async Task<ServiceResult<AuthenticatedUser>?> SignInLinkedUserAsync(AscendantEmpireContext context, 
        string providerKey, 
        CancellationToken cancelToken)
    {
        UserExternalLogin? link = await context.UserExternalLogins
            .Include(uel => uel.User)
            .SingleOrDefaultAsync(uel => uel.ProviderType == ExternalLoginProviderType.Microsoft
                && uel.ProviderKey == providerKey, 
                cancelToken);

        if (link is null)
        {
            return null;
        }

        if (link.User.InactiveReasonType != InactiveReasonType.Active)
        {
            logger.LogInformation("Microsoft sign-in refused: user {Username} (Id {UserId} is {InactiveReasonType}).",
                link.User.Username,
                link.User.Id,
                link.User.InactiveReasonType);

            return ServiceResult<AuthenticatedUser>.Forbidden(AccountRules.ACCOUNT_UNAVAILABLE_MESSAGE);
        }

        // Read the grants now so the token the API mints carries them; a change made after this point takes effect on the user's next refresh.
        IReadOnlyCollection<PermissionType> permissions = await context.GetUserPermissionsAsync(link.UserId, cancelToken);

        logger.LogInformation("User {Username} (Id {UserId}) logged in.", link.User.Username, link.User.Id);

        return ServiceResult<AuthenticatedUser>.Succeed(new AuthenticatedUser(link.UserId, link.User.Username, permissions));
    }
}
