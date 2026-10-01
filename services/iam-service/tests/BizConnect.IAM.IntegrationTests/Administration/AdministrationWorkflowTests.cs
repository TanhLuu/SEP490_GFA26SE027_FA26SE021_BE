using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Invitations;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using BizConnect.IAM.IntegrationTests.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;

[Trait("Category", "Persistence")]
public sealed partial class AdministrationWorkflowTests : IAsyncLifetime
{
    private readonly PostgresFixture fixture = new();
    private AccountApiFactory api = null!;
    private const string Password = "InvitationTestPass42!";
    private sealed record User(Account Account, Session Session, Scope Scope);
    private sealed record Actor(Guid AccountId, Guid SessionId, bool IsAuthenticated) : ICurrentAccount;
    public async Task InitializeAsync()
    { await fixture.InitializeAsync(); api = new(fixture, authorizationSeed: true); using var client = api.CreateClient(); }
    public async Task DisposeAsync() { await api.DisposeAsync(); await fixture.DisposeAsync(); }
    private async Task<T> Service<T>(Func<IServiceProvider, Task<T>> work)
    { using var scope = api.Services.CreateScope(); return await work(scope.ServiceProvider); }
    private async Task<T> Invoke<TService, T>(User? user, Func<TService, Task<T>> work) where TService : notnull
    {
        using var scope = api.Services.CreateScope();
        var actor = new Actor(user?.Account.AccountId ?? Guid.Empty, user?.Session.SessionId ?? Guid.Empty, user is not null);
        return await work(ActivatorUtilities.CreateInstance<TService>(scope.ServiceProvider, actor));
    }
    private Task<T> Invite<T>(User? user, Func<AccessInvitationService, Task<T>> work) => Invoke(user, work);
    private Task<T> Admin<T>(User user, Func<AccountAdministrationService, Task<T>> work) => Invoke(user, work);
    private Task<T> Roles<T>(User user, Func<RoleManagementService, Task<T>> work) => Invoke(user, work);
    private static async Task<IamException> Reject(Func<Task> work, string? code = null)
    { var error = await Assert.ThrowsAsync<IamException>(work); if (code is not null) Assert.Equal(code, error.Code); return error; }
    private async Task<Account> Account(string? email = null, AccountStatus status = AccountStatus.ACTIVE, bool verified = true)
    {
        await using var db = fixture.CreateContext(); var account = TestData.Account(email); var now = api.Clock.GetUtcNow();
        account.Status = status; account.EmailVerifiedAt = verified ? now : null;
        var hash = await Service(sp => Task.FromResult(sp.GetRequiredService<IPasswordHasher>().HashPassword(Password)));
        db.Accounts.Add(account); db.AccountSecurityStates.Add(new() { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now });
        db.PasswordCredentials.Add(new() { AccountId = account.AccountId, PasswordHash = hash, Algorithm = "ASPNETCORE_IDENTITY_PBKDF2_V3", PasswordChangedAt = now, CredentialVersion = 1 });
        await db.SaveChangesAsync(); return account;
    }
    private async Task<Session> Session(Account account, bool mfa = false)
    {
        await using var db = fixture.CreateContext(); var session = TestData.Session(account.AccountId); var now = api.Clock.GetUtcNow();
        session.CreatedAt = session.LastSeenAt = now; session.IdleExpiresAt = now.AddHours(1); session.AbsoluteExpiresAt = now.AddDays(1); session.MfaVerifiedAt = mfa ? now : null;
        db.Sessions.Add(session); var refresh = TestData.RefreshToken(session.SessionId); refresh.IssuedAt = now; refresh.ExpiresAt = now.AddDays(1); db.RefreshTokens.Add(refresh);
        await db.SaveChangesAsync(); return session;
    }
    private async Task<User> UserWithRole(string code = "SUPER_ADMIN")
    {
        var account = await Account(); var target = new Scope(code == "SUPER_ADMIN" ? ScopeType.PLATFORM : code == "ASSOCIATION_ADMIN" ? ScopeType.TENANT : ScopeType.COMPANY, code == "SUPER_ADMIN" ? null : Guid.NewGuid());
        await Service(sp => sp.GetRequiredService<ISystemRoleAssignmentService>().GrantAsync(new(account.AccountId, code, target.Type, target.Id, RoleGrantSourceType.DOMAIN_EVENT)));
        return new(account, await Session(account, code != "BUSINESS_OWNER"), target);
    }
    private async Task<RoleView> CustomRole(User owner, params string[] permissions)
    {
        var role = await Roles(owner, s => s.CreateAsync(new() { Code = "STAFF_" + Guid.NewGuid().ToString("N"), Name = "Staff",
            OwnerScopeType = owner.Scope.Type == ScopeType.TENANT ? OwnerScopeType.TENANT : OwnerScopeType.COMPANY, OwnerScopeId = owner.Scope.Id }));
        return await Roles(owner, s => s.ReplacePermissionsAsync(role.RoleId, new() { Version = role.Version, PermissionCodes = permissions.ToList() }));
    }
    private async Task<(InvitationView View, string Token)> Invitation(User owner, string? email = null, RoleView? role = null)
    {
        role ??= await CustomRole(owner, "iam.roles.read"); email ??= $"{Guid.NewGuid():N}@example.test";
        var view = await Invite(owner, s => s.CreateAsync(new() { InviteeEmail = email, RoleId = role.RoleId, TargetScopeType = owner.Scope.Type, TargetScopeId = owner.Scope.Id!.Value }));
        return (view, api.Invitations.LastToken(view.InviteeEmail));
    }
    private Task<InvitationAcceptance> Register(string token) => Invite(null, s => s.RegisterAsync(new() { Token = token, Password = Password, DisplayName = "Invited staff", Phone = "0900000000" }));
    private Task<AdminAccountView> State(User actor, Account target, string action, long? version = null) => Admin(actor,
        s => s.ChangeStateAsync(target.AccountId, action, new() { Reason = "Security test action", Version = version ?? target.Version }));
}
