using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Authentication.Classes;
using AscendantEmpire.Application.Features.Authentication.Handlers;
using AscendantEmpire.Domain.Entities.Identity;
using AscendantEmpire.Domain.Enums.Authentication;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace AscendantEmpire.Tests.Handlers.Authentication;

/// <summary>
/// Covers <see cref="MicrosoftSignInHandler"/> and <see cref="CompleteMicrosoftSignUpHandler"/>: finding a returning player by their Microsoft identity, and
/// creating the account the first time.
/// </summary>
/// <remarks>
/// On the in-memory tier: both handlers stick to ordinary queries and a single save. The double-submit race recovery depends on a unique index rejecting the
/// save, which the in-memory provider never does, so that path is reviewed rather than tested here.
/// </remarks>
[TestFixture]
internal class MicrosoftSignInHandlerTests : InMemoryTestBase
{
    private const string _PROVIDER_KEY = "9188040d-6c67-4c5b-b112-36a304b66dad/44444444-4444-4444-4444-444444444444";

    #region Sign-in

    [Test, Description("A returning player is found by their Microsoft identity and signed in with their own permissions, so the token minted for them carries their grants.")]
    public async Task SignIn_ShouldReturnUserForLinkedAccountAsync()
    {
        User user = await SeedLinkedUserAsync("alice");
        await SeedPermissionAsync(user.Id, PermissionType.CreateGame);

        var result = await NewSignInHandler().Handle(new MicrosoftSignInRequest(_PROVIDER_KEY), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));
            Assert.That(result.SuccessValue!.SignedInUser, Is.Not.Null);
            Assert.That(result.SuccessValue!.SignedInUser!.UserId, Is.EqualTo(user.Id));
            Assert.That(result.SuccessValue!.SignedInUser!.Username, Is.EqualTo("alice"));
            Assert.That(result.SuccessValue!.SignedInUser!.Permissions, Is.EquivalentTo(new[] { PermissionType.CreateGame }));
        }
    }

    [Test, Description("An identity with no link succeeds with no user, which tells the frontend to ask for a username, and creates nothing until that username is chosen.")]
    public async Task SignIn_ShouldReportUsernameRequiredForUnknownAccountAsync()
    {
        var result = await NewSignInHandler().Handle(new MicrosoftSignInRequest(_PROVIDER_KEY), CancellationToken.None);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));
            Assert.That(result.SuccessValue!.SignedInUser, Is.Null);
            Assert.That(await context.Users.CountAsync(), Is.Zero);
            Assert.That(await context.UserExternalLogins.CountAsync(), Is.Zero);
        }
    }

    [TestCase(InactiveReasonType.PreActivation, Description = "An account still awaiting activation can't sign in with Microsoft any more than with a password.")]
    [TestCase(InactiveReasonType.Quit, Description = "A player who quit can't come back in through their Microsoft link.")]
    [TestCase(InactiveReasonType.Banned, Description = "A banned player can't get round the ban by signing in with Microsoft.")]
    [TestCase(InactiveReasonType.Deleted, Description = "A deleted account stays unreachable through its Microsoft link.")]
    public async Task SignIn_ShouldRefuseInactiveLinkedAccountAsync(InactiveReasonType inactiveReasonType)
    {
        await SeedLinkedUserAsync("alice", inactiveReasonType);

        var result = await NewSignInHandler().Handle(new MicrosoftSignInRequest(_PROVIDER_KEY), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(result.Errors, Does.Contain(AccountRules.ACCOUNT_UNAVAILABLE_MESSAGE));
        }
    }

    #endregion

    #region Complete sign-up

    [Test, Description("A first sign-up creates a password-less user with the default player permissions and a link to the identity, so the next sign-in finds them.")]
    public async Task Complete_ShouldCreateAccountWithoutPasswordAsync()
    {
        var result = await NewCompleteHandler().Handle(new CompleteMicrosoftSignUpRequest(_PROVIDER_KEY, "alice", null), CancellationToken.None);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        User stored = await context.Users.SingleAsync();
        List<PermissionType> permissions = await context.UserPermissions.Where(up => up.UserId == stored.Id).Select(up => up.Permission).ToListAsync();
        UserExternalLogin link = await context.UserExternalLogins.SingleAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created));
            Assert.That(result.SuccessValue!.UserId, Is.EqualTo(stored.Id));
            Assert.That(stored.Username, Is.EqualTo("alice"));
            Assert.That(stored.PasswordHash, Is.Null);
            Assert.That(stored.InactiveReasonType, Is.EqualTo(InactiveReasonType.Active));
            Assert.That(permissions, Is.EquivalentTo(new[] { PermissionType.CreateGame, PermissionType.JoinGame }));
            Assert.That(link.UserId, Is.EqualTo(stored.Id));
            Assert.That(link.ProviderType, Is.EqualTo(ExternalLoginProviderType.Microsoft));
            Assert.That(link.ProviderKey, Is.EqualTo(_PROVIDER_KEY));
        }
    }

    [Test, Description("A username already held by a password account is a conflict, and nothing is created, since Microsoft and password players share one namespace.")]
    public async Task Complete_ShouldRejectTakenUsernameAsync()
    {
        await SeedUserAsync("alice");

        var result = await NewCompleteHandler().Handle(new CompleteMicrosoftSignUpRequest(_PROVIDER_KEY, "alice", null), CancellationToken.None);

        await AssertConflictAndNothingCreatedAsync(result);
    }

    [Test, Description("Surrounding spaces don't get a taken username past the check, because it is trimmed before it is compared.")]
    public async Task Complete_ShouldRejectTakenUsernameWithSurroundingSpacesAsync()
    {
        await SeedUserAsync("alice");

        var result = await NewCompleteHandler().Handle(new CompleteMicrosoftSignUpRequest(_PROVIDER_KEY, "  alice  ", null), CancellationToken.None);

        await AssertConflictAndNothingCreatedAsync(result);
    }

    [Test, Description("Repeating the sign-up for an identity that is already linked signs in its existing user and creates nothing, so a double-submit is harmless.")]
    public async Task Complete_ShouldSignInAlreadyLinkedAccountWithoutCreatingAnotherAsync()
    {
        User user = await SeedLinkedUserAsync("alice");

        var result = await NewCompleteHandler().Handle(new CompleteMicrosoftSignUpRequest(_PROVIDER_KEY, "bob", null), CancellationToken.None);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Success));
            Assert.That(result.SuccessValue!.UserId, Is.EqualTo(user.Id));
            Assert.That(result.SuccessValue!.Username, Is.EqualTo("alice"));
            Assert.That(await context.Users.CountAsync(), Is.EqualTo(1));
            Assert.That(await context.UserExternalLogins.CountAsync(), Is.EqualTo(1));
        }
    }

    [TestCase(InactiveReasonType.PreActivation, Description = "Repeating the sign-up doesn't sign in a linked account still awaiting activation.")]
    [TestCase(InactiveReasonType.Quit, Description = "Repeating the sign-up doesn't sign in a linked account whose player quit.")]
    [TestCase(InactiveReasonType.Banned, Description = "Repeating the sign-up is no way round a ban on the linked account.")]
    [TestCase(InactiveReasonType.Deleted, Description = "Repeating the sign-up doesn't revive a deleted linked account.")]
    public async Task Complete_ShouldRefuseInactiveAlreadyLinkedAccountAsync(InactiveReasonType inactiveReasonType)
    {
        await SeedLinkedUserAsync("alice", inactiveReasonType);

        var result = await NewCompleteHandler().Handle(new CompleteMicrosoftSignUpRequest(_PROVIDER_KEY, "bob", null), CancellationToken.None);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(result.Errors, Does.Contain(AccountRules.ACCOUNT_UNAVAILABLE_MESSAGE));
            Assert.That(await context.Users.CountAsync(), Is.EqualTo(1));
        }
    }

    #endregion

    #region Helpers

    private MicrosoftSignInHandler NewSignInHandler() => new(NullLogger<MicrosoftSignInHandler>.Instance, DbFactory);

    private CompleteMicrosoftSignUpHandler NewCompleteHandler() => new(NullLogger<CompleteMicrosoftSignUpHandler>.Instance, DbFactory);

    private async Task AssertConflictAndNothingCreatedAsync(ServiceResultBase.ServiceResult<AuthenticatedUser> result)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Conflict));
            Assert.That(await context.Users.CountAsync(), Is.EqualTo(1));
            Assert.That(await context.UserExternalLogins.CountAsync(), Is.Zero);
        }
    }

    private async Task<User> SeedUserAsync(string username, InactiveReasonType inactiveReasonType = InactiveReasonType.Active)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        User user = new()
        {
            Username = username,
            CreatedAt = DateTimeOffset.UtcNow,
            InactiveReasonType = inactiveReasonType,
        };

        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task<User> SeedLinkedUserAsync(string username, InactiveReasonType inactiveReasonType = InactiveReasonType.Active)
    {
        User user = await SeedUserAsync(username, inactiveReasonType);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UserExternalLogins.Add(new UserExternalLogin
        {
            UserId = user.Id,
            ProviderType = ExternalLoginProviderType.Microsoft,
            ProviderKey = _PROVIDER_KEY,
            CreatedAt = DateTimeOffset.UtcNow,
        });

        await context.SaveChangesAsync();
        return user;
    }

    private async Task SeedPermissionAsync(int userId, PermissionType permission)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.UserPermissions.Add(new UserPermission { UserId = userId, Permission = permission, GrantedAt = DateTimeOffset.UtcNow });
        await context.SaveChangesAsync();
    }

    #endregion
}
