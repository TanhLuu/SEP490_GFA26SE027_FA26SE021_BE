using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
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
            || command.LifecycleVersion < 1 || command.Action is not ("PREPARE" or "ACTIVATE" or "REVOKE"))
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
                    if ((await ledger.ProcessedForAccountAsync(EventType, command.AccountId, cancel)).Where(x => x.AggregateId != command.TenantId)
                        .Select(x => x.Payload.Deserialize<PlatformTenantAccessCommand>(Json)!)
                        .Where(x => x.AccountId == command.AccountId).GroupBy(x => x.TenantId)
                        .Any(g => g.MaxBy(x => x.LifecycleVersion)!.Action != "REVOKE"))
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

    private static string State(string action) => action == "PREPARE" ? "PREPARED" : action == "ACTIVATE" ? "ACTIVE" : "REVOKED";
}
