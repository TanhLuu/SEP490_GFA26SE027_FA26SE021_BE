using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator;

// Password exists only in the request process and the confidential post-commit email call, never in Inbox/Outbox.
public sealed class ProvisionAdministratorCommandHandler(IProvisioningLedger ledger, IProvisioningLookups lookups,
    IAccountLifecycleStore accounts, IPasswordHasher hasher, PasswordPolicy policy, IAdministratorWelcomeSender sender, TimeProvider clock)
    : IRequestHandler<ProvisionAdministratorCommand, ProvisionAdministratorResult>
{
    private const string EventType = "platform.association-administrator-created.v1";
    private sealed record Evidence(ProvisionAdministratorCommand Command, Guid AccountId, bool EmailAccepted);

    public async Task<ProvisionAdministratorResult> Handle(ProvisionAdministratorCommand command, CancellationToken ct)
    {
        if (command.CommandId == Guid.Empty || command.TenantId == Guid.Empty || command.CreatedByAccountId == Guid.Empty)
            throw new IamException("INVALID_TENANT_ACCESS_COMMAND");
        var email = AccountValidation.Email(command.Email);
        var profile = AccountValidation.Profile(command.DisplayName, null);
        command = command with { Email = email, DisplayName = profile.DisplayName };
        string? password = null;
        var replay = await ledger.InLockAsync<ProvisionAdministratorResult?>(async cancel =>
        {
            var previous = await ledger.InboxAsync(command.CommandId, cancel);
            if (previous is not null)
            {
                var evidence = previous.EventType == EventType ? previous.Payload.Deserialize<Evidence>() : null;
                if (evidence is null || evidence.Command != command) throw new IamException("COMMAND_INTEGRITY_VIOLATION", ErrorKind.Conflict);
                return new(evidence.AccountId, evidence.EmailAccepted);
            }
            // Never replace an existing person's credential just because a Super Admin entered their email.
            if (await lookups.EmailTakenAsync(email, null, cancel)) throw new IamException("EMAIL_ALREADY_REGISTERED", ErrorKind.Conflict);
            var adminRole = await lookups.IsEffectivePlatformSuperAdminAsync(command.CreatedByAccountId, clock.GetUtcNow(), cancel);
            var creator = await accounts.FindAccountAsync(command.CreatedByAccountId, cancel);
            if (!adminRole || creator?.Status != AccountStatus.ACTIVE || creator.EmailVerifiedAt is null) throw new IamException("FORBIDDEN", ErrorKind.Forbidden);
            password = TemporaryPassword.Generate(policy);
            var accountId = Guid.NewGuid(); var now = clock.GetUtcNow();
            accounts.AddRegistration(
                new Account { AccountId = accountId, Email = email, DisplayName = profile.DisplayName,
                    Status = AccountStatus.ACTIVE, EmailVerifiedAt = now, CreationSource = AccountCreationSource.INVITATION,
                    CreatedByAccountId = command.CreatedByAccountId, StatusChangedAt = now, CreatedAt = now, UpdatedAt = now },
                new AccountSecurityState { AccountId = accountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new PasswordCredential { AccountId = accountId, PasswordHash = hasher.HashPassword(password),
                    Algorithm = hasher.Algorithm, PasswordChangedAt = now, MustChangePassword = true });
            ledger.AddInbox(new InboxMessage { EventId = command.CommandId, EventType = EventType, ProducerService = "platform-tenant-service",
                AggregateType = "Tenant", AggregateId = command.TenantId, PayloadVersion = 1,
                Payload = JsonSerializer.SerializeToDocument(new Evidence(command, accountId, false)),
                OccurredAt = now, ReceivedAt = now, ProcessedAt = now, Status = InboxMessageStatus.PROCESSED });
            await ledger.SaveAsync(cancel);
            return null;
        }, ct);
        if (replay is not null) return replay;
        var inbox = await ledger.InboxAsync(command.CommandId, ct) ?? throw new InvalidOperationException("Provisioning evidence missing.");
        var accountId = inbox.Payload.Deserialize<Evidence>()!.AccountId;
        bool accepted;
        try { accepted = await sender.SendAdministratorWelcomeAsync(command.CommandId, accountId, email, profile.DisplayName, password!, ct); }
        finally { password = null; }
        inbox.Payload = JsonSerializer.SerializeToDocument(new Evidence(command, accountId, accepted));
        await ledger.SaveAsync(ct);
        return new(accountId, accepted);
    }
}
