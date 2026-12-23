using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;

// Processed Inbox JSON is the durable preparation and lifecycle fence. No active assignment is created by PREPARE.
public sealed class PlatformTenantAccessCommandHandler(IProvisioningLedger ledger, IProvisioningLookups lookups,
    IAccountLifecycleStore accounts, ISystemRoleAssignmentService roles, TimeProvider clock)
    : IRequestHandler<PlatformTenantAccessCommand, PlatformTenantAccessResult>
{
    public const string EventType = "platform.tenant-access.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<PlatformTenantAccessResult> Handle(PlatformTenantAccessCommand command, CancellationToken ct)
    {
        if (command.CommandId == Guid.Empty || command.AccountId == Guid.Empty || command.TenantId == Guid.Empty
            || command.LifecycleVersion < 1 || command.Action is not ("PREPARE" or "ACTIVATE" or "REVOKE" or "RELEASE"))
            throw new IamException("INVALID_TENANT_ACCESS_COMMAND");
        return ledger.InLockAsync(async cancel =>
        {
            var payload = JsonSerializer.SerializeToDocument(command, Json);
            var same = await ledger.InboxAsync(command.CommandId, cancel);
            if (same is not null)
            {
                if (same.EventType != EventType || same.ProducerService != "platform-tenant-service"
                    || !JsonNode.DeepEquals(JsonNode.Parse(same.Payload.RootElement.GetRawText()), JsonNode.Parse(payload.RootElement.GetRawText())))
                    throw new IamException("COMMAND_INTEGRITY_VIOLATION", ErrorKind.Conflict);
                return new PlatformTenantAccessResult(State(command.Action), true);
            }
            var commands = (await ledger.ProcessedForAggregateAsync(EventType, command.TenantId, cancel))
                .Select(x => x.Payload.Deserialize<PlatformTenantAccessCommand>(Json)!).ToArray();
            if (commands.Any(x => x.AccountId != command.AccountId)) throw new IamException("TENANT_ADMIN_OWNERSHIP_CONFLICT", ErrorKind.Conflict);
            var latest = commands.OrderByDescending(x => x.LifecycleVersion).FirstOrDefault();
            if (latest is not null && command.LifecycleVersion == latest.LifecycleVersion && command.Action != latest.Action)
                throw new IamException("LIFECYCLE_VERSION_CONFLICT", ErrorKind.Conflict);
            var stale = latest is not null && command.LifecycleVersion <= latest.LifecycleVersion;
            if (!stale)
            {
                if (command.Action == "PREPARE")
                {
                    var account = await accounts.FindAccountAsync(command.AccountId, cancel);
                    if (account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null)
                        throw new IamException("ACCOUNT_NOT_ELIGIBLE", ErrorKind.Conflict);
                    if (await lookups.HasActiveAssignmentAsync(command.AccountId, clock.GetUtcNow(), cancel))
                        throw new IamException("ROLE_ALREADY_ASSIGNED", ErrorKind.Conflict);
                    // A durable preparation cannot reserve this account for a second tenant concurrently.
                    if (await AssociationAdminBinding.ExistsAsync(ledger, command.AccountId, command.TenantId, cancel))
                        throw new IamException("ADMIN_PREPARATION_ALREADY_RESERVED", ErrorKind.Conflict);
                }
                else if (command.Action == "ACTIVATE")
                {
                    // A preparation, or an earlier revocation of this same owner (the tenant's commands all name one
                    // account), proves the account administered this tenant: reopening a closed tenant restores it even
                    // when the tenant predates the prepare/activate handshake (seeded associations).
                    if (!commands.Any(x => x.Action is "PREPARE" or "REVOKE")) throw new IamException("ADMIN_NOT_PREPARED", ErrorKind.Conflict);
                    if (await lookups.ActiveAssociationAdminAsync(command.AccountId, command.TenantId, clock.GetUtcNow(), cancel) is null)
                        await roles.GrantAsync(new(command.AccountId, "ASSOCIATION_ADMIN", ScopeType.TENANT, command.TenantId,
                            RoleGrantSourceType.DOMAIN_EVENT, command.CommandId), cancel);
                }
                else if (command.Action == "RELEASE")
                    await ReleaseAsync(command, commands, cancel);
                else
                {
                    var assignment = await lookups.ActiveAssociationAdminAsync(command.AccountId, command.TenantId, clock.GetUtcNow(), cancel);
                    if (assignment is not null) await roles.RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "PLATFORM_TENANT_NOT_OPERATIONAL", cancel);
                }
            }
            ledger.AddInbox(new InboxMessage
            {
                EventId = command.CommandId, EventType = EventType, ProducerService = "platform-tenant-service",
                AggregateType = "Tenant", AggregateId = command.TenantId, PayloadVersion = 1, Payload = payload,
                OccurredAt = clock.GetUtcNow(), ReceivedAt = clock.GetUtcNow(), ProcessedAt = clock.GetUtcNow(), Status = InboxMessageStatus.PROCESSED
            });
            await ledger.SaveAsync(cancel);
            return new PlatformTenantAccessResult(State(stale ? latest!.Action : command.Action), stale);
        }, ct);
    }

    /// <summary>The association's setup was cancelled before it ever operated: its administrator account, created only for
    /// it, gives its email back so the same person can be invited again. The account itself stays (locked, no sessions) as
    /// the actor of what it did. An account this association did not create is never renamed.</summary>
    private async Task ReleaseAsync(PlatformTenantAccessCommand command, IReadOnlyCollection<PlatformTenantAccessCommand> commands, CancellationToken ct)
    {
        if (commands.Any(x => x.Action is "ACTIVATE" or "REVOKE")) throw new IamException("ADMIN_ALREADY_ACTIVATED", ErrorKind.Conflict);
        var created = (await ledger.ProcessedForAggregateAsync(ProvisionAdministratorCommandHandler.EventType, command.TenantId, ct))
            .Any(x => x.Payload.RootElement.TryGetProperty("AccountId", out var id) && id.TryGetGuid(out var accountId) && accountId == command.AccountId);
        if (!created) return;
        var account = await accounts.LockAccountAsync(command.AccountId, ct) ?? throw new IamException("ACCOUNT_NOT_FOUND", ErrorKind.NotFound);
        var now = clock.GetUtcNow();
        if (await lookups.HasActiveAssignmentAsync(command.AccountId, now, ct)) throw new IamException("ROLE_ALREADY_ASSIGNED", ErrorKind.Conflict);
        var state = await accounts.SecurityAsync(command.AccountId, ct) ?? throw new IamException("ACCOUNT_NOT_ELIGIBLE");
        var previous = account.Status;
        account.Email = $"cancelled-{account.AccountId:N}@cancelled.invalid"; account.EmailVerifiedAt = null;
        account.Status = AccountStatus.SUSPENDED; account.StatusReason = ReleaseReason;
        account.StatusChangedByAccountId = null; account.StatusChangedAt = account.UpdatedAt = now;
        state.SecurityStamp = Guid.NewGuid(); state.UpdatedAt = now;
        await accounts.InvalidateAsync(account.AccountId, AccountActionTokenPurpose.PASSWORD_RESET, now, ct);
        await accounts.InvalidateAsync(account.AccountId, AccountActionTokenPurpose.EMAIL_VERIFICATION, now, ct);
        await accounts.RevokeSessionsAsync(account.AccountId, now, ct);
        accounts.AddEvent(new OutboxMessage
        {
            EventId = Guid.NewGuid(), EventType = "AccountLocked", AggregateType = "Account", AggregateId = account.AccountId, PayloadVersion = 1,
            OccurredAt = now,
            Payload = JsonSerializer.SerializeToDocument(new { targetAccountId = account.AccountId, action = "ASSOCIATION_SETUP_CANCELLED", reason = ReleaseReason,
                change = new { previousStatus = previous.ToString(), status = AccountStatus.SUSPENDED.ToString() }, occurredAt = now })
        });
    }

    private const string ReleaseReason = "Hiệp hội đã hủy khởi tạo; email được trả lại để dùng cho tài khoản khác.";

    private static string State(string action) => action switch { "PREPARE" => "PREPARED", "ACTIVATE" => "ACTIVE", "RELEASE" => "RELEASED", _ => "REVOKED" };
}
