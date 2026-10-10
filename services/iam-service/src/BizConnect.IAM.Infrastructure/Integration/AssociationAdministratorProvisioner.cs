using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Notification;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Integration;

public sealed record ProvisionAdministratorCommand(Guid CommandId, Guid TenantId, Guid CreatedByAccountId, string Email, string DisplayName);
public sealed record ProvisionAdministratorResult(Guid AccountId, bool EmailAccepted);
// Password exists only in the request process and the confidential post-commit email call, never in Inbox/Outbox.
public sealed class AssociationAdministratorProvisioner(IAMDbContext db, IPasswordHasher hasher, PasswordPolicy policy,
    NotificationEmailSender sender, TimeProvider clock)
{
    private const string EventType = "platform.association-administrator-created.v1";
    private sealed record Evidence(ProvisionAdministratorCommand Command, Guid AccountId, bool EmailAccepted);
    public async Task<ProvisionAdministratorResult> CreateAsync(ProvisionAdministratorCommand command, CancellationToken ct)
    {
        if (command.CommandId == Guid.Empty || command.TenantId == Guid.Empty || command.CreatedByAccountId == Guid.Empty)
            throw new IamException("INVALID_TENANT_ACCESS_COMMAND");
        var email = AccountValidation.Email(command.Email);
        var profile = AccountValidation.Profile(command.DisplayName, null);
        command = command with { Email = email, DisplayName = profile.DisplayName };
        string? password = null;
        Guid accountId;
        await using (var tx = await db.Database.BeginTransactionAsync(ct))
        {
            await AuthorizationStore.LockAsync(db, ct);
            var previous = await db.InboxMessages.SingleOrDefaultAsync(i => i.EventId == command.CommandId, ct);
            if (previous is not null)
            {
                var evidence = previous.EventType == EventType ? previous.Payload.Deserialize<Evidence>() : null;
                if (evidence is null || evidence.Command != command) throw new IamException("COMMAND_INTEGRITY_VIOLATION", ErrorKind.Conflict);
                return new(evidence.AccountId, evidence.EmailAccepted);
            }
            // Never replace an existing person's credential just because a Super Admin entered their email.
            if (await db.Accounts.AnyAsync(a => a.Email.ToLower() == email, ct)) throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            var adminRole = await (from assignment in db.AccountRoleAssignments join role in db.Roles on assignment.RoleId equals role.RoleId
                where assignment.AccountId == command.CreatedByAccountId && assignment.Status == RoleAssignmentStatus.ACTIVE && assignment.RevokedAt == null
                    && assignment.EffectiveFrom <= clock.GetUtcNow() && (assignment.ExpiresAt == null || assignment.ExpiresAt > clock.GetUtcNow())
                    && assignment.TargetScopeType == ScopeType.PLATFORM && assignment.TargetScopeId == null
                    && role.RoleType == RoleType.SYSTEM && role.Code == "SUPER_ADMIN" && role.Status == RoleStatus.ACTIVE
                    && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null
                select assignment).AnyAsync(ct);
            var creator = await db.Accounts.SingleOrDefaultAsync(a => a.AccountId == command.CreatedByAccountId, ct);
            if (!adminRole || creator?.Status != AccountStatus.ACTIVE || creator.EmailVerifiedAt is null) throw new IamException("FORBIDDEN", ErrorKind.Forbidden);
            password = "Aa1!" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            policy.Validate(password);
            accountId = Guid.NewGuid(); var now = clock.GetUtcNow();
            db.Accounts.Add(new Account { AccountId = accountId, Email = email, DisplayName = profile.DisplayName,
                Status = AccountStatus.ACTIVE, EmailVerifiedAt = now, CreationSource = AccountCreationSource.INVITATION,
                CreatedByAccountId = command.CreatedByAccountId, StatusChangedAt = now, CreatedAt = now, UpdatedAt = now });
            db.PasswordCredentials.Add(new PasswordCredential { AccountId = accountId, PasswordHash = hasher.HashPassword(password),
                Algorithm = hasher.Algorithm, PasswordChangedAt = now, MustChangePassword = true });
            db.AccountSecurityStates.Add(new AccountSecurityState { AccountId = accountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now });
            db.InboxMessages.Add(new InboxMessage { EventId = command.CommandId, EventType = EventType, ProducerService = "platform-tenant-service",
                AggregateType = "Tenant", AggregateId = command.TenantId, PayloadVersion = 1,
                Payload = JsonSerializer.SerializeToDocument(new Evidence(command, accountId, false)),
                OccurredAt = now, ReceivedAt = now, ProcessedAt = now, Status = InboxMessageStatus.PROCESSED });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        }
        bool accepted;
        try { accepted = await sender.SendAdministratorWelcomeAsync(command.CommandId, accountId, email, profile.DisplayName, password, ct); }
        finally { password = null; }
        var inbox = await db.InboxMessages.SingleAsync(i => i.EventId == command.CommandId, ct);
        inbox.Payload = JsonSerializer.SerializeToDocument(new Evidence(command, accountId, accepted));
        await db.SaveChangesAsync(ct);
        return new(accountId, accepted);
    }
}
