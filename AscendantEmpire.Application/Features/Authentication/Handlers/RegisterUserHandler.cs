using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Common.Messaging;
using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Authentication.Classes;
using AscendantEmpire.Application.Features.Authentication.Services;
using AscendantEmpire.Domain.Entities.Identity;
using AscendantEmpire.Domain.Enums.Authentication;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using static AscendantEmpire.Application.Common.ServiceResultBase;

namespace AscendantEmpire.Application.Features.Authentication.Handlers;

/// <summary>
/// Creates a new user account from a chosen username and password.
/// </summary>
public record RegisterUserRequest(
    string Username,
    string Password,
    string? Email
) : IRequest<ServiceResult<AuthenticatedUser>>;

internal class RegisterUserRequestValidator : Validator<RegisterUserRequest>
{
    public RegisterUserRequestValidator()
    {
        RuleFor(x => x.Username).ValidUsername();

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(8).WithMessage("Password must be at least 8 characters.");

        RuleFor(x => x.Email)
            .ValidOptionalEmail().When(x => string.IsNullOrWhiteSpace(x.Email) == false);
    }
}

internal class RegisterUserHandler(
    ILogger<RegisterUserHandler> logger,
    IDbContextFactory<AscendantEmpireContext> dbFactory,
    IPasswordHasher<User> passwordHasher
) : IRequestHandler<RegisterUserRequest, ServiceResult<AuthenticatedUser>>
{
    public async Task<ServiceResult<AuthenticatedUser>> Handle(RegisterUserRequest request, CancellationToken cancelToken)
    {
        await using AscendantEmpireContext context = await dbFactory.CreateDbContextAsync(cancelToken);

        // Usernames are the login key, so reject duplicates up front with a clear message.
        // (The unique index is the real guarantee; this just gives a friendlier error.)
        string username = request.Username.Trim();
        bool usernameTaken = await context.IsUsernameTakenAsync(username, cancelToken);

        if (usernameTaken)
        {
            logger.LogInformation("Registration rejected: username {Username} is already taken.", username);
            return ServiceResult<AuthenticatedUser>.Conflict("That username is already taken.");
        }

        User user = new()
        {
            Username = username,
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
            // Never store the plaintext password — only the hash.
            PasswordHash = string.Empty,
            CreatedAt = DateTimeOffset.UtcNow,
            InactiveReasonType = InactiveReasonType.Active,
        };

        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        context.Users.Add(user);
        await context.SaveChangesAsync(cancelToken);

        // Grant the ordinary player capabilities so a new account can play straight away.
        DateTimeOffset grantedAt = DateTimeOffset.UtcNow;

        foreach (PermissionType permission in AccountRules.DefaultPermissions)
        {
            context.UserPermissions.Add(new UserPermission
            {
                UserId = user.Id,
                Permission = permission,
                GrantedAt = grantedAt,
            });
        }

        await context.SaveChangesAsync(cancelToken);

        logger.LogInformation("Registered new user {Username} (Id {UserId}).", user.Username, user.Id);

        return ServiceResult<AuthenticatedUser>.Created(new AuthenticatedUser(user.Id, user.Username, AccountRules.DefaultPermissions));
    }
}
