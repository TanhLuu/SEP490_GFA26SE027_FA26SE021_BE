using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Integration;

public sealed record PlatformTenantAccessCommand(Guid CommandId, Guid AccountId, Guid TenantId, long LifecycleVersion, string Action);
public sealed record PlatformTenantAccessResult(string State, bool AlreadyApplied);

// Processed Inbox JSON is the durable preparation and lifecycle fence. No active assignment is created by PREPARE.
public sealed class PlatformTenantAccessProcessor(IAMDbContext db, ISystemRoleAssignmentService roles, TimeProvider clock)
{
    public async Task<PlatformTenantAccessResult> HandleAsync(PlatformTenantAccessCommand command, CancellationToken ct)
    {
        if (command.CommandId == Guid.Empty || command.AccountId == Guid.Empty || command.TenantId == Guid.Empty
            || command.LifecycleVersion < 1 || command.Action is not ("PREPARE" or "ACTIVATE" or "REVOKE"))
            throw new IamException("INVALID_TENANT_ACCESS_COMMAND");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await AuthorizationStore.LockAsync(db, ct);
        var payload = JsonSerializer.SerializeToDocument(command, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var same = await db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == command.CommandId, ct);
        if (same is not null)
        {
            if (same.EventType != "platform.tenant-access.v1" || same.ProducerService != "platform-tenant-service"
                || !JsonNode.DeepEquals(JsonNode.Parse(same.Payload.RootElement.GetRawText()), JsonNode.Parse(payload.RootElement.GetRawText())))
                throw new IamException("COMMAND_INTEGRITY_VIOLATION", ErrorKind.Conflict);
            return new(State(command.Action), true);
        }
        var previous = await db.InboxMessages.AsNoTracking().Where(x => x.EventType == "platform.tenant-access.v1"
            && x.AggregateId == command.TenantId && x.Status == InboxMessageStatus.PROCESSED).ToArrayAsync(ct);
        var commands = previous.Select(x => x.Payload.Deserialize<PlatformTenantAccessCommand>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!).ToArray();
        if (commands.Any(x => x.AccountId != command.AccountId)) throw new IamException("TENANT_ADMIN_OWNERSHIP_CONFLICT", ErrorKind.Conflict);
        var latest = commands.OrderByDescending(x => x.LifecycleVersion).FirstOrDefault();
        if (latest is not null && command.LifecycleVersion == latest.LifecycleVersion && command.Action != latest.Action)
            throw new IamException("LIFECYCLE_VERSION_CONFLICT", ErrorKind.Conflict);
        var stale = latest is not null && command.LifecycleVersion <= latest.LifecycleVersion;
        if (!stale)
        {
            if (command.Action == "PREPARE")
            {
                var account = await db.Accounts.SingleOrDefaultAsync(x => x.AccountId == command.AccountId, ct);
                if (account?.Status != AccountStatus.ACTIVE || account.EmailVerifiedAt is null)
                    throw new IamException("ACCOUNT_NOT_ELIGIBLE", ErrorKind.Conflict);
                var occupied = await db.AccountRoleAssignments.AnyAsync(x => x.AccountId == command.AccountId
                    && x.Status == RoleAssignmentStatus.ACTIVE && (x.ExpiresAt == null || x.ExpiresAt > clock.GetUtcNow()), ct);
                if (occupied) throw new IamException("ROLE_ALREADY_ASSIGNED", ErrorKind.Conflict);
                // A durable preparation cannot reserve this account for a second tenant concurrently.
                var reservations = await db.InboxMessages.AsNoTracking().Where(x => x.EventType == "platform.tenant-access.v1"
                    && x.Status == InboxMessageStatus.PROCESSED && x.AggregateId != command.TenantId).ToArrayAsync(ct);
                if (reservations.Select(x => x.Payload.Deserialize<PlatformTenantAccessCommand>(new JsonSerializerOptions(JsonSerializerDefaults.Web))!)
                    .Where(x => x.AccountId == command.AccountId).GroupBy(x => x.TenantId)
                    .Any(g => g.MaxBy(x => x.LifecycleVersion)!.Action != "REVOKE"))
                    throw new IamException("ADMIN_PREPARATION_ALREADY_RESERVED", ErrorKind.Conflict);
            }
            else if (command.Action == "ACTIVATE")
            {
                if (!commands.Any(x => x.Action == "PREPARE")) throw new IamException("ADMIN_NOT_PREPARED", ErrorKind.Conflict);
                var assignment = await ActiveAssignment(command, ct);
                if (assignment is null)
                    await roles.GrantAsync(new(command.AccountId, "ASSOCIATION_ADMIN", ScopeType.TENANT, command.TenantId,
                        RoleGrantSourceType.DOMAIN_EVENT, command.CommandId), ct);
            }
            else
            {
                var assignment = await ActiveAssignment(command, ct);
                if (assignment is not null) await roles.RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "PLATFORM_TENANT_NOT_OPERATIONAL", ct);
            }
        }
        db.InboxMessages.Add(new InboxMessage
        {
            EventId = command.CommandId, EventType = "platform.tenant-access.v1", ProducerService = "platform-tenant-service",
            AggregateType = "Tenant", AggregateId = command.TenantId, PayloadVersion = 1, Payload = payload,
            OccurredAt = clock.GetUtcNow(), ReceivedAt = clock.GetUtcNow(), ProcessedAt = clock.GetUtcNow(), Status = InboxMessageStatus.PROCESSED
        });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new(State(stale ? latest!.Action : command.Action), stale);
    }
    private Task<AccountRoleAssignment?> ActiveAssignment(PlatformTenantAccessCommand command, CancellationToken ct) =>
        (from assignment in db.AccountRoleAssignments
         join role in db.Roles on assignment.RoleId equals role.RoleId
         where assignment.AccountId == command.AccountId && assignment.TargetScopeType == ScopeType.TENANT
            && assignment.TargetScopeId == command.TenantId && assignment.Status == RoleAssignmentStatus.ACTIVE
            && (assignment.ExpiresAt == null || assignment.ExpiresAt > clock.GetUtcNow())
            && role.Code == "ASSOCIATION_ADMIN" && role.RoleType == RoleType.SYSTEM
            && role.OwnerScopeType == OwnerScopeType.PLATFORM && role.OwnerScopeId == null
         select assignment).SingleOrDefaultAsync(ct);
    private static string State(string action) => action == "PREPARE" ? "PREPARED" : action == "ACTIVATE" ? "ACTIVE" : "REVOKED";
}
