using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Net.Http.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Invitations;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;
public sealed partial class AdministrationWorkflowTests
{
    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Invitation_recipient_binding_single_grant_and_atomic_concurrency()
    {
        var owner = await UserWithRole("ASSOCIATION_ADMIN");
        var account = await Account();
        var staff = new User(account, await Session(account), owner.Scope);
        var invitation = await Invitation(owner, account.Email);
        await using var before = fixture.CreateContext();
        var credentialBefore = await before.PasswordCredentials.AsNoTracking().SingleAsync(x => x.AccountId == account.AccountId);
        var inspection = await Invite(null, s => s.InspectAsync(invitation.Token));
        Assert.True(inspection.AccountExists);
        Assert.True(inspection.Valid);
        var accepted = await Invite(staff, s => s.AcceptAsync(invitation.Token));
        Assert.False(accepted.AccountCreated);
        var retry = await Invite(staff, s => s.AcceptAsync(invitation.Token));
        Assert.Equal(accepted.AssignmentId, retry.AssignmentId);
        await Reject(() => Invite(owner, s => s.AcceptAsync(invitation.Token)), "INVITATION_EMAIL_MISMATCH");
        await Reject(() => Invite(owner, s => s.CancelAsync(invitation.View.InvitationId, new() { Version = 1 })), "INVITATION_INVALID");
        await using var db = fixture.CreateContext();
        var row = await db.AccessInvitations.SingleAsync();
        var tokens = api.Services.GetRequiredService<ISecureTokenService>();
        Assert.Equal(tokens.Hash(invitation.Token), row.TokenHash);
        Assert.Equal(32, row.TokenHash.Length);
        Assert.DoesNotContain(invitation.Token, JsonSerializer.Serialize(row));
        Assert.All(await db.OutboxMessages.ToListAsync(), x => Assert.DoesNotContain(invitation.Token, x.Payload.RootElement.GetRawText()));
        var credentialAfter = await db.PasswordCredentials.SingleAsync(x => x.AccountId == account.AccountId);
        Assert.Equal(credentialBefore.PasswordHash, credentialAfter.PasswordHash);
        Assert.Equal(credentialBefore.CredentialVersion, credentialAfter.CredentialVersion);
        Assert.Equal(AccessInvitationStatus.ACCEPTED, row.Status);
        Assert.Equal(account.AccountId, row.AcceptedByAccountId);
        Assert.NotNull(row.AcceptedAt);
        Assert.Equal(1, row.Version);
        var assignment = Assert.Single(await db.AccountRoleAssignments.Where(a => a.AccountId == account.AccountId).ToListAsync());
        Assert.Equal(RoleGrantSourceType.INVITATION, assignment.GrantSourceType);
        Assert.Equal(row.InvitationId, assignment.GrantSourceId);
        Assert.Equal(owner.Scope.Id, assignment.TargetScopeId);
        Assert.Equal(RoleAssignmentStatus.ACTIVE, assignment.Status);
        await AssertConcurrentAcceptAndRegistrationRollback();
        await AssertRoleConflictsAndTwoInvitationRace();
        await AssertAssociationInvitationScopes();
    }

    private async Task AssertRoleConflictsAndTwoInvitationRace()
    {
        var owner = await UserWithRole("ASSOCIATION_ADMIN");
        var role = await CustomRole(owner, "iam.roles.read");
        foreach (var code in new[] { "SUPER_ADMIN", "ASSOCIATION_ADMIN", "BUSINESS_OWNER", "CUSTOM" })
        {
            User recipient;
            if (code == "CUSTOM")
            {
                var account = await Account();
                recipient = new(account, await Session(account), owner.Scope);
                await Roles(owner, s => s.GrantAsync(new() { AccountId = account.AccountId, RoleId = role.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = owner.Scope.Id }));
            }
            else recipient = await UserWithRole(code);
            var invitation = await Invitation(owner, recipient.Account.Email, role);
            var auth = await ApiLogin(recipient.Account, code is "SUPER_ADMIN" or "ASSOCIATION_ADMIN");
            using var client = auth.Client;
            await using var db = fixture.CreateContext();
            var events = await db.OutboxMessages.CountAsync();
            var response = await client.PostAsJsonAsync("/api/access-invitations/accept", new { token = invitation.Token });
            Assert.Equal(System.Net.HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal("ROLE_ALREADY_ASSIGNED", await Error(response));
            Assert.DoesNotContain("ux_account", await response.Content.ReadAsStringAsync());
            Assert.Equal(events, await db.OutboxMessages.CountAsync());
            Assert.Equal(AccessInvitationStatus.PENDING, (await db.AccessInvitations.AsNoTracking().SingleAsync(i => i.InvitationId == invitation.View.InvitationId)).Status);
            Assert.Single(await db.AccountRoleAssignments.Where(a => a.AccountId == recipient.Account.AccountId && a.Status == RoleAssignmentStatus.ACTIVE).ToListAsync());
        }
        var zero = await Account();
        var user = new User(zero, await Session(zero), owner.Scope);
        var a = await Invitation(owner, zero.Email, role);
        var b = await Invitation(owner, zero.Email, await CustomRole(owner, "iam.roles.read"));
        async Task<string> Accept(string token)
        { try { await Invite(user, s => s.AcceptAsync(token)); return "ok"; } catch (IamException e) { return e.Code; } }
        var result = await Task.WhenAll(Accept(a.Token), Accept(b.Token));
        Assert.Single(result, x => x == "ok"); Assert.Single(result, x => x == "ROLE_ALREADY_ASSIGNED");
        await using var verify = fixture.CreateContext();
        Assert.Single(await verify.AccountRoleAssignments.Where(x => x.AccountId == zero.AccountId && x.Status == RoleAssignmentStatus.ACTIVE).ToListAsync());
        var rows = await verify.AccessInvitations.Where(x => x.InvitationId == a.View.InvitationId || x.InvitationId == b.View.InvitationId).ToListAsync();
        Assert.Single(rows, i => i.Status == AccessInvitationStatus.ACCEPTED);
        Assert.Single(rows, i => i.Status == AccessInvitationStatus.PENDING && i.AcceptedByAccountId == null);
    }

    private async Task AssertAssociationInvitationScopes()
    {
        var owner = await UserWithRole("ASSOCIATION_ADMIN");
        var role = await CustomRole(owner, "iam.role_assignments.read");
        var foreign = await UserWithRole("ASSOCIATION_ADMIN");
        var foreignRole = await CustomRole(foreign);
        await Reject(() => Invite(owner, s => s.CreateAsync(new() { InviteeEmail = "foreign@example.test", RoleId = foreignRole.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = owner.Scope.Id!.Value })), "INVALID_ASSIGNMENT_SCOPE");
        await using var db = fixture.CreateContext();
        var system = await db.Roles.SingleAsync(r => r.Code == "ASSOCIATION_ADMIN");
        await Reject(() => Invite(owner, s => s.CreateAsync(new() { InviteeEmail = "system@example.test", RoleId = system.RoleId, TargetScopeType = ScopeType.TENANT, TargetScopeId = owner.Scope.Id!.Value })), "INVITATION_ROLE_INVALID");
        await Reject(() => Invite(owner, s => s.CreateAsync(new() { InviteeEmail = "company@example.test", RoleId = role.RoleId, TargetScopeType = ScopeType.COMPANY, TargetScopeId = Guid.NewGuid() })), "INVALID_ASSIGNMENT_SCOPE");
        var unit = Guid.NewGuid();
        using var unitApi = api.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IScopeRelationshipValidator>();
            services.AddSingleton<IScopeRelationshipValidator>(new UnitRelationship(owner.Scope.Id!.Value, unit));
        }));
        // Share the existing fixture/clock, substituting only authoritative UNIT relationship evidence.
        using var host = unitApi.CreateClient();
        using var scope = unitApi.Services.CreateScope();
        var service = ActivatorUtilities.CreateInstance<AccessInvitationService>(scope.ServiceProvider, new Actor(owner.Account.AccountId, owner.Session.SessionId, true));
        await Reject(() => service.CreateAsync(new() { InviteeEmail = "unit@example.test", RoleId = role.RoleId, TargetScopeType = ScopeType.UNIT, TargetScopeId = Guid.NewGuid() }), "FORBIDDEN");
        var view = await service.CreateAsync(new() { InviteeEmail = "unit@example.test", RoleId = role.RoleId, TargetScopeType = ScopeType.UNIT, TargetScopeId = unit });
        var accepted = await service.RegisterAsync(new() { Token = api.Invitations.LastToken(view.InviteeEmail), Password = Password, DisplayName = "Unit staff" });
        Assert.Equal(unit, (await db.AccountRoleAssignments.AsNoTracking().SingleAsync(x => x.AssignmentId == accepted.AssignmentId)).TargetScopeId);
        var cancelled = await Invitation(owner);
        await Invite(owner, s => s.CancelAsync(cancelled.View.InvitationId, new() { Version = cancelled.View.Version }));
        await Reject(() => Register(cancelled.Token), "INVITATION_INVALID");
        var expired = await Invitation(owner);
        api.Clock.Advance(TimeSpan.FromDays(8));
        await Reject(() => Register(expired.Token), "INVITATION_INVALID");
    }

    private async Task AssertConcurrentAcceptAndRegistrationRollback()
    {
        var owner = await UserWithRole("ASSOCIATION_ADMIN");
        var invitation = await Invitation(owner);
        async Task<string> Attempt()
        {
            try
            {
                await Register(invitation.Token);
                return "ok";
            }
            catch (IamException e)
            {
                return e.Code;
            }
        }

        var results = await Task.WhenAll(Attempt(), Attempt());
        Assert.Single(results, x => x == "ok");
        Assert.Contains("INVITATION_INVALID", results);
        await using (var db = fixture.CreateContext())
        {
            Assert.Single(await db.Accounts.Where(a => a.Email == invitation.View.InviteeEmail).ToListAsync());
            Assert.Single(await db.AccountRoleAssignments.Where(a => a.GrantSourceId == invitation.View.InvitationId).ToListAsync());
        }

        var another = await Invitation(owner);
        using (var scope = api.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var failing = new FailingConsumeStore(sp.GetRequiredService<IAccessInvitationStore>());
            var service = ActivatorUtilities.CreateInstance<AccessInvitationService>(sp, failing);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.RegisterAsync(new() { Token = another.Token, Password = Password, DisplayName = "Rollback" }));
        }

        await using var verify = fixture.CreateContext();
        Assert.False(await verify.Accounts.AnyAsync(a => a.Email == another.View.InviteeEmail));
        Assert.Equal(AccessInvitationStatus.PENDING, (await verify.AccessInvitations.SingleAsync(i => i.InvitationId == another.View.InvitationId)).Status);
        Assert.False(await verify.AccountRoleAssignments.AnyAsync(a => a.GrantSourceId == another.View.InvitationId));
    }

    private sealed class FailingConsumeStore(IAccessInvitationStore inner) : IAccessInvitationStore
    {
        public Task<AccessInvitation?> FindAsync(Guid id, CancellationToken ct) => inner.FindAsync(id, ct);
        public Task<AccessInvitation?> FindAsync(byte[] h, CancellationToken ct) => inner.FindAsync(h, ct);
        public Task<bool> PendingAsync(string e, Guid r, Scope s, DateTimeOffset n, Guid? x, CancellationToken ct) => inner.PendingAsync(e, r, s, n, x, ct);
        public Task<bool> CancelAsync(AccessInvitation i, DateTimeOffset n, CancellationToken ct) => inner.CancelAsync(i, n, ct);
        public async Task<bool> ConsumeAsync(AccessInvitation i, Guid a, DateTimeOffset n, CancellationToken ct)
        {
            await inner.ConsumeAsync(i, a, n, ct);
            throw new InvalidOperationException("Injected transaction failure");
        }

        public Task<AccountRoleAssignment?> AcceptedAssignmentAsync(Guid i, Guid a, CancellationToken ct) => inner.AcceptedAssignmentAsync(i, a, ct);
        public Task<Page<InvitationView>> ListAsync(Scope s, AccessInvitationStatus? st, string? e, int p, int size, CancellationToken ct) => inner.ListAsync(s, st, e, p, size, ct);
        public void Add(AccessInvitation i) => inner.Add(i);
    }

    private sealed class UnitRelationship(Guid tenant, Guid unit) : IScopeRelationshipValidator
    {
        public Task<bool> IsUnitWithinTenantAsync(Guid u, Guid t, CancellationToken ct) => Task.FromResult(u == unit && t == tenant);
    }
}
