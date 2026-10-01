using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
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
