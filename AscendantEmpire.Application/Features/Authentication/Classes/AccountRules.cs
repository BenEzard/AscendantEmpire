using AscendantEmpire.Application.Common.Validation;
using AscendantEmpire.Domain.Entities.Identity;
using AscendantEmpire.Domain.Enums.Authentication;

namespace AscendantEmpire.Application.Features.Authentication.Classes;

internal static class AccountRules
{
    public const string ACCOUNT_UNAVAILABLE_MESSAGE = "This account can't be signed in to.";

    /// <summary>
    /// What a brand-new account is granted: the ordinary player capabilities, and nothing that reaches a developer tool.
    /// </summary>
    public static readonly IReadOnlyCollection<PermissionType> DefaultPermissions = [PermissionType.CreateGame, PermissionType.JoinGame];

    public static IRuleBuilder<T, string?> ValidUsername<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .NotEmpty().WithMessage("Username is required.")
            .MaximumLength(User.USERNAME_MAX_LENGTH).WithMessage($"Username must be {User.USERNAME_MAX_LENGTH} characters or fewer.");
    }

    /// <summary>
    /// Checks an email that is present. The caller decides when it is absent, with <c>When</c>, since only the caller can read the property.
    /// </summary>
    public static IRuleBuilder<T, string?> ValidOptionalEmail<T>(this IRuleBuilder<T, string?> rule)
    {
        return rule
            .MaximumLength(User.EMAIL_MAX_LENGTH).WithMessage($"Email must be {User.EMAIL_MAX_LENGTH} characters or fewer.")
            .EmailAddress().WithMessage("Email must be a valid email address.");
    }

}
