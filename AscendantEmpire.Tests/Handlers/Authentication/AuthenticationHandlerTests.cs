using AscendantEmpire.Application.Common;
using AscendantEmpire.Application.Data;
using AscendantEmpire.Application.Features.Authentication.Classes;
using AscendantEmpire.Application.Features.Authentication.Handlers;
using AscendantEmpire.Application.Features.Authentication.Services;
using AscendantEmpire.Application.Options;
using AscendantEmpire.Domain.Entities.Games;
using AscendantEmpire.Domain.Entities.Identity;
using AscendantEmpire.Domain.Enums.Authentication;
using AscendantEmpire.Domain.Enums.Games;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

using System.ComponentModel;

using DescriptionAttribute = NUnit.Framework.DescriptionAttribute;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace AscendantEmpire.Tests.Handlers.Authentication;

/// <summary>
/// Covers the register / login / enter-game handlers using an in-memory database. These
/// handlers don't rely on SQL-Server-only features (the duplicate-username check is done in
/// code, not via the unique index), so the fast in-memory provider is sufficient.
/// </summary>
internal class AuthenticationHandlerTests : InMemoryTestBase
{
    private IPasswordHasher<User> _passwordHasher = null!;
    private RefreshSessionService _refreshSessions = null!;

    [SetUp]
    public void Setup()
    {
        _passwordHasher = new PasswordHasher<User>();
        _refreshSessions = new RefreshSessionService(NullLogger<RefreshSessionService>.Instance, DbFactory, MsOptions.Create(new RefreshSessionSettings()));
    }

    #region Register

    [Test, Description("Registering an available username creates a user whose password is stored hashed, not in plaintext.")]
    public async Task Register_ShouldCreateUserWithHashedPasswordAsync()
    {
        var handler = new RegisterUserHandler(NullLogger<RegisterUserHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new RegisterUserRequest("alice", "password123", null), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Created));
            Assert.That(result.SuccessValue!.Username, Is.EqualTo("alice"));
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        User stored = await context.Users.SingleAsync(u => u.Username == "alice");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.PasswordHash, Is.Not.Empty);
            Assert.That(stored.PasswordHash, Is.Not.EqualTo("password123"));
            Assert.That(stored.InactiveAt, Is.Null);
            Assert.That(stored.InactiveReasonType, Is.EqualTo(InactiveReasonType.Active));
        }
    }

    [Test, Description("Getting auth users returns the projected user records including inactivity metadata.")]
    public async Task GetUsers_ShouldReturnProjectedAuthUsersAsync()
    {
        DateTimeOffset inactiveAt = new(2026, 6, 27, 12, 0, 0, TimeSpan.Zero);

        User activeUser = await SeedUserAsync("alice", "password123");
        User inactiveUser = await SeedUserAsync("banned-user", "password123", inactiveAt, InactiveReasonType.Banned, "banned@example.com");

        var handler = new GetUsersHandler(DbFactory);

        var result = await handler.Handle(new GetUsersRequest(), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.SuccessValue, Is.Not.Null);
            Assert.That(result.SuccessValue!.Select(user => user.Id), Is.EqualTo(new[] { activeUser.Id, inactiveUser.Id }));
        }

        var users = result.SuccessValue!.ToArray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(users[0].Username, Is.EqualTo("alice"));
            Assert.That(users[0].Email, Is.Null);
            Assert.That(users[0].InactiveAt, Is.Null);
            Assert.That(users[0].InactiveReasonType, Is.EqualTo(InactiveReasonType.Active));

            Assert.That(users[1].Username, Is.EqualTo("banned-user"));
            Assert.That(users[1].Email, Is.EqualTo("banned@example.com"));
            Assert.That(users[1].InactiveAt, Is.EqualTo(inactiveAt));
            Assert.That(users[1].InactiveReasonType, Is.EqualTo(InactiveReasonType.Banned));
        }
    }

    [Test, Description("Setting a user inactive stores the requested non-active reason and records the inactive timestamp.")]
    public async Task SetUserInactive_ShouldSetReasonAndTimestampAsync()
    {
        User user = await SeedUserAsync("quitter", "password123");

        var handler = new SetUserInactiveHandler(NullLogger<SetUserInactiveHandler>.Instance, DbFactory, _refreshSessions);

        var result = await handler.Handle(new SetUserInactiveRequest(user.Id, InactiveReasonType.Quit), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        User stored = await context.Users.SingleAsync(u => u.Id == user.Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.InactiveReasonType, Is.EqualTo(InactiveReasonType.Quit));
            Assert.That(stored.InactiveAt, Is.Not.Null);
        }
    }

    [Test, Description("Setting a user back to Active clears the inactive timestamp.")]
    public async Task SetUserInactive_ShouldClearTimestampWhenReactivatedAsync()
    {
        DateTimeOffset inactiveAt = new(2026, 6, 27, 12, 0, 0, TimeSpan.Zero);
        User user = await SeedUserAsync("reactivate-me", "password123", inactiveAt, InactiveReasonType.Banned);

        var handler = new SetUserInactiveHandler(NullLogger<SetUserInactiveHandler>.Instance, DbFactory, _refreshSessions);

        var result = await handler.Handle(new SetUserInactiveRequest(user.Id, InactiveReasonType.Active), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.SuccessNoContent));
        }

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        User stored = await context.Users.SingleAsync(u => u.Id == user.Id);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stored.InactiveReasonType, Is.EqualTo(InactiveReasonType.Active));
            Assert.That(stored.InactiveAt, Is.Null);
        }
    }

    [Test, Description("Making a user inactive revokes every session they hold and nobody else's, so the block reaches people already signed in.")]
    public async Task SetUserInactive_ShouldRevokeOnlyThatUsersSessionsAsync()
    {
        User banned = await SeedUserAsync("banned", "password123");
        User bystander = await SeedUserAsync("bystander", "password123");
        DateTimeOffset expiresAt = DateTimeOffset.UtcNow.AddDays(14);

        IssuedSession firstSession = await _refreshSessions.IssueAsync(banned.Id, null, null, expiresAt, CancellationToken.None);
        IssuedSession secondSession = await _refreshSessions.IssueAsync(banned.Id, null, null, expiresAt, CancellationToken.None);
        IssuedSession bystanderSession = await _refreshSessions.IssueAsync(bystander.Id, null, null, expiresAt, CancellationToken.None);

        var handler = new SetUserInactiveHandler(NullLogger<SetUserInactiveHandler>.Instance, DbFactory, _refreshSessions);

        await handler.Handle(new SetUserInactiveRequest(banned.Id, InactiveReasonType.Banned), CancellationToken.None);

        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();
        Dictionary<int, RefreshRevocationReason?> reasons = await context.RefreshSessions.ToDictionaryAsync(s => s.Id, s => s.RevokedReason);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(reasons[firstSession.SessionId], Is.EqualTo(RefreshRevocationReason.UserDeactivated));
            Assert.That(reasons[secondSession.SessionId], Is.EqualTo(RefreshRevocationReason.UserDeactivated));
            Assert.That(reasons[bystanderSession.SessionId], Is.Null);
        }
    }

    [Test, Description("Setting a user to Active leaves their sessions alone, so re-saving an active account does not sign them out.")]
    public async Task SetUserInactive_ShouldKeepSessionsWhenSetToActiveAsync()
    {
        User user = await SeedUserAsync("still-active", "password123");
        IssuedSession issued = await _refreshSessions.IssueAsync(user.Id, null, null, DateTimeOffset.UtcNow.AddDays(14), CancellationToken.None);

        var handler = new SetUserInactiveHandler(NullLogger<SetUserInactiveHandler>.Instance, DbFactory, _refreshSessions);

        await handler.Handle(new SetUserInactiveRequest(user.Id, InactiveReasonType.Active), CancellationToken.None);

        RefreshedSession? refreshed = await _refreshSessions.RotateAsync(issued.RefreshToken, CancellationToken.None);
        Assert.That(refreshed, Is.Not.Null);
    }

    [Test, Description("Setting inactivity for an unknown user returns NotFound.")]
    public async Task SetUserInactive_ShouldReturnNotFoundForUnknownUserAsync()
    {
        var handler = new SetUserInactiveHandler(NullLogger<SetUserInactiveHandler>.Instance, DbFactory, _refreshSessions);

        var result = await handler.Handle(new SetUserInactiveRequest(999, InactiveReasonType.Deleted), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.NotFound));
        }
    }

    [Test, Description("Registering an already-taken username is rejected with a Conflict.")]
    public async Task Register_ShouldRejectDuplicateUsernameAsync()
    {
        await SeedUserAsync("bob", "secretpass");

        var handler = new RegisterUserHandler(NullLogger<RegisterUserHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new RegisterUserRequest("bob", "differentpass", null), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Conflict));
        }
    }
    #endregion  

    #region Login
    [Test, Description("Logging in with the correct password returns the user's identity.")]
    public async Task Login_ShouldSucceedWithCorrectPasswordAsync()
    {
        User user = await SeedUserAsync("carol", "correct-horse");

        var handler = new LoginHandler(NullLogger<LoginHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new LoginRequest("carol", "correct-horse"), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.SuccessValue!.UserId, Is.EqualTo(user.Id));
            Assert.That(result.SuccessValue!.Username, Is.EqualTo("carol"));
        }
    }

    [Test, Description("Logging in with a wrong password is forbidden.")]
    public async Task Login_ShouldFailWithWrongPasswordAsync()
    {
        await SeedUserAsync("dave", "the-right-one");

        var handler = new LoginHandler(NullLogger<LoginHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new LoginRequest("dave", "the-wrong-one"), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
        }
    }

    [TestCase(InactiveReasonType.PreActivation, Description = "The right password does not sign in a PreActivation account, and the answer does not name its state.")]
    [TestCase(InactiveReasonType.Quit, Description = "The right password does not sign in a Quit account, and the answer does not name its state.")]
    [TestCase(InactiveReasonType.Banned, Description = "The right password does not sign in a Banned account, and the answer does not name its state.")]
    [TestCase(InactiveReasonType.Deleted, Description = "The right password does not sign in a Deleted account, and the answer does not name its state.")]
    public async Task Login_ShouldRefuseInactiveUserAsync(InactiveReasonType inactiveReasonType)
    {
        await SeedUserAsync("inactive", "correct-horse", DateTimeOffset.UtcNow, inactiveReasonType);

        var handler = new LoginHandler(NullLogger<LoginHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new LoginRequest("inactive", "correct-horse"), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(result.Errors, Is.EqualTo(new[] { AccountRules.ACCOUNT_UNAVAILABLE_MESSAGE }));
        }
    }

    [Test, Description("A wrong password on an inactive account gets the ordinary answer, so a guesser cannot learn that the username exists.")]
    public async Task Login_ShouldNotRevealInactiveUserToAWrongPasswordAsync()
    {
        await SeedUserAsync("inactive", "the-right-one", DateTimeOffset.UtcNow, InactiveReasonType.Banned);

        var handler = new LoginHandler(NullLogger<LoginHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new LoginRequest("inactive", "the-wrong-one"), CancellationToken.None);

        Assert.That(result.Errors, Is.EqualTo(new[] { "Invalid username or password." }));
    }

    [Test, Description("Logging in as an unknown user is forbidden (and indistinguishable from a wrong password).")]
    public async Task Login_ShouldFailForUnknownUserAsync()
    {
        var handler = new LoginHandler(NullLogger<LoginHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new LoginRequest("nobody", "whatever"), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
        }
    }

    [Test, Description("A user with no password hash (a Microsoft-only account) gets the ordinary invalid-credentials answer, " +
        "not an exception from a password hasher")]
    public async Task Login_ShouldRejectUserWithNoPasswordHashAsync()
    {
        string user = "microsoft-only";
        await SeedUserAsync(user, password: null);

        var handler = new LoginHandler(NullLogger<LoginHandler>.Instance, DbFactory, _passwordHasher);

        var result = await handler.Handle(new LoginRequest(user, "any-password"), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
            Assert.That(result.Errors, Does.Contain("Invalid username or password."));
        }
    }
    #endregion

    #region Enter game 
    [Test, Description("Entering a game the user has a player in returns the game and player context.")]
    public async Task EnterGame_ShouldReturnContextWhenUserHasPlayerAsync()
    {
        User user = await SeedUserAsync("erin", "passphrase1");
        await SeedGameAsync(gameId: 7);
        Player player = await SeedPlayerAsync(playerId: 70, gameId: 7, userId: user.Id);

        var handler = new EnterGameHandler(NullLogger<EnterGameHandler>.Instance, DbFactory);

        var result = await handler.Handle(new EnterGameRequest(user.Id, 7), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.True);
            Assert.That(result.SuccessValue!.UserId, Is.EqualTo(user.Id));
            Assert.That(result.SuccessValue!.Username, Is.EqualTo("erin"));
            Assert.That(result.SuccessValue!.GameId, Is.EqualTo(7));
            Assert.That(result.SuccessValue!.PlayerId, Is.EqualTo(player.Id));
        }
    }

    [Test, Description("An inactive user cannot enter a game, since each entry mints a fresh access token and would let them outlive the block.")]
    public async Task EnterGame_ShouldForbidInactiveUserAsync()
    {
        User user = await SeedUserAsync("gina", "passphrase3", DateTimeOffset.UtcNow, InactiveReasonType.Banned);
        await SeedGameAsync(gameId: 9);
        await SeedPlayerAsync(playerId: 90, gameId: 9, userId: user.Id);

        var handler = new EnterGameHandler(NullLogger<EnterGameHandler>.Instance, DbFactory);

        var result = await handler.Handle(new EnterGameRequest(user.Id, 9), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
        }
    }

    [Test, Description("Entering a game the user has no player in is forbidden.")]
    public async Task EnterGame_ShouldForbidWhenUserHasNoPlayerAsync()
    {
        User user = await SeedUserAsync("frank", "passphrase2");
        await SeedGameAsync(gameId: 8);
        // A player exists in the game, but it belongs to someone else (UserId null).
        await SeedPlayerAsync(playerId: 80, gameId: 8, userId: null);

        var handler = new EnterGameHandler(NullLogger<EnterGameHandler>.Instance, DbFactory);

        var result = await handler.Handle(new EnterGameRequest(user.Id, 8), CancellationToken.None);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(result.HasSucceeded, Is.False);
            Assert.That(result.StatusCode, Is.EqualTo(ServiceResultStatus.Forbidden));
        }
    }
    #endregion

    #region Helpers
    private async Task<User> SeedUserAsync(
        string username,
        string? password,
        DateTimeOffset? inactiveAt = null,
        InactiveReasonType inactiveReasonType = InactiveReasonType.Active,
        string? email = null)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        User user = new()
        {
            Username = username,
            Email = email,
            PasswordHash = null!,
            CreatedAt = DateTimeOffset.UtcNow,
            InactiveAt = inactiveAt,
            InactiveReasonType = inactiveReasonType,
        };

        if (password is not null)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
        }

        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private async Task SeedGameAsync(int gameId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        context.GameIndex.Add(new GameIndex
        {
            Id = gameId,
            GameName = $"Game {gameId}",
            NumberOfPlayers = 1,
            CreatedAt = DateTimeOffset.UtcNow,
            CreationStatus = GameCreationStatus.SetupComplete,
            PlayStatus = GamePlayStatus.InProgress,
            GenerationSeed = 0,
            BattleMapSize = 50,
        });
        await context.SaveChangesAsync();
    }

    private async Task<Player> SeedPlayerAsync(int playerId, int gameId, int? userId)
    {
        await using AscendantEmpireContext context = await DbFactory.CreateDbContextAsync();

        Player player = new()
        {
            Id = playerId,
            GameId = gameId,
            UserId = userId,
            Status = PlayerStatus.Active,
            RulerName = $"Ruler {playerId}",
            RulerTitle = $"Title {playerId}",
            FactionName = $"Faction {playerId}",
            PeopleName = "People",
            Demonym = "Person",
            Language = "Language",
            RulerPortraitPath = "/portraits/01_western_king.png",
            CampaignOffsetId = playerId,
        };

        context.Players.Add(player);
        await context.SaveChangesAsync();
        return player;
    }
    #endregion
}
