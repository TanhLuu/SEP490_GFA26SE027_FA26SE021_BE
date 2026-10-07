using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Integration;

public sealed record CompanyOwnerAccessCommand(Guid CommandId, Guid AccountId, Guid CompanyId,
    long LifecycleVersion, string Action);
public sealed record CompanyOwnerAccessResult(string State, bool AlreadyApplied, Guid? AssignmentId);

// Sibling of PlatformTenantAccessProcessor. Reuses the Inbox and canonical SYSTEM role machinery.
public sealed class CompanyOwnerAccessProcessor(IAMDbContext db, ISystemRoleAssignmentService roles, TimeProvider clock)
{
    private const string EventType = "company.owner-access.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<CompanyOwnerAccessResult> HandleAsync(CompanyOwnerAccessCommand command, CancellationToken ct)
    {
        if (command.CommandId == Guid.Empty || command.AccountId == Guid.Empty || command.CompanyId == Guid.Empty
            || command.LifecycleVersion < 1 || command.Action != "ACTIVATE")
            throw new IamException("INVALID_COMPANY_OWNER_COMMAND");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await AuthorizationStore.LockAsync(db, ct);
        var payload = JsonSerializer.SerializeToDocument(command, Json);
        var same = await db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == command.CommandId, ct);
        if (same is not null && (same.EventType != EventType || same.ProducerService != "company-membership-service"
            || same.PayloadVersion != 1 || same.AggregateType != "Company" || same.AggregateId != command.CompanyId
            || !JsonNode.DeepEquals(JsonNode.Parse(same.Payload.RootElement.GetRawText()), JsonNode.Parse(payload.RootElement.GetRawText()))))
            throw new IamException("COMMAND_INTEGRITY_VIOLATION", ErrorKind.Conflict);
        var history = await db.InboxMessages.AsNoTracking().Where(x => x.EventType == EventType
            && x.AggregateId == command.CompanyId && x.Status == InboxMessageStatus.PROCESSED).ToArrayAsync(ct);
        var previous = history.Select(x => x.Payload.Deserialize<CompanyOwnerAccessCommand>(Json)!).ToArray();
        if (previous.Any(x => x.AccountId != command.AccountId))
            throw new IamException("COMPANY_OWNER_CONFLICT", ErrorKind.Conflict);
        var assignment = await ActiveAssignment(command, ct);
        // Approval is a single provisioning point. Replays (even with another transport ID/version)
        // must not resurrect an assignment that IAM subsequently revoked or expired.
        var alreadyApplied = same?.Status == InboxMessageStatus.PROCESSED || previous.Length != 0 || assignment is not null;
        var row = same ?? new InboxMessage
        {
            EventId = command.CommandId, EventType = EventType, ProducerService = "company-membership-service",
            AggregateType = "Company", AggregateId = command.CompanyId, PayloadVersion = 1, Payload = payload,
            OccurredAt = clock.GetUtcNow(), ReceivedAt = clock.GetUtcNow(), Status = InboxMessageStatus.PENDING
        };
        if (same is null)
        {
            db.InboxMessages.Add(row);
            await db.SaveChangesAsync(ct);
        }
        await tx.CreateSavepointAsync("company_owner_effects", ct);
        try
        {
            if (!alreadyApplied)
            {
                // Respect existing Platform preparations; the account cannot occupy two SYSTEM contexts.
                var reservations = await db.InboxMessages.AsNoTracking().Where(x => x.EventType == "platform.tenant-access.v1"
                    && x.Status == InboxMessageStatus.PROCESSED).ToArrayAsync(ct);
                if (reservations.Select(x => x.Payload.Deserialize<PlatformTenantAccessCommand>(Json)!)
                    .Where(x => x.AccountId == command.AccountId).GroupBy(x => x.TenantId)
                    .Any(g => g.MaxBy(x => x.LifecycleVersion)!.Action != "REVOKE"))
                    throw new IamException("ADMIN_PREPARATION_ALREADY_RESERVED", ErrorKind.Conflict);
                await roles.GrantAsync(new(command.AccountId, "BUSINESS_OWNER", ScopeType.COMPANY, command.CompanyId,
                    RoleGrantSourceType.DOMAIN_EVENT, command.CommandId), ct);
                await db.SaveChangesAsync(ct);
                assignment = await ActiveAssignment(command, ct);
            }
            row.Status = InboxMessageStatus.PROCESSED; row.ProcessedAt = clock.GetUtcNow(); row.LastError = null;
            await db.SaveChangesAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception failure)
        {
            // Preserve failed identity evidence while rolling back ALL grant/outbox effects.
            await tx.RollbackToSavepointAsync("company_owner_effects", ct);
            db.ChangeTracker.Clear();
            row = await db.InboxMessages.SingleAsync(x => x.EventId == command.CommandId, ct);
            row.Status = InboxMessageStatus.FAILED; row.RetryCount++;
            row.LastError = failure is IamException iamFailure ? iamFailure.Code : "OWNER_PROCESSING_FAILED";
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
            throw;
        }
        await tx.CommitAsync(ct);
        return new(assignment is null ? "INACTIVE" : "ACTIVE", alreadyApplied, assignment?.AssignmentId);
    }

    private Task<AccountRoleAssignment?> ActiveAssignment(CompanyOwnerAccessCommand command, CancellationToken ct) =>
        (from a in db.AccountRoleAssignments
         join r in db.Roles on a.RoleId equals r.RoleId
         where a.AccountId == command.AccountId && a.TargetScopeType == ScopeType.COMPANY
            && a.TargetScopeId == command.CompanyId && a.Status == RoleAssignmentStatus.ACTIVE && a.RevokedAt == null
            && a.EffectiveFrom <= clock.GetUtcNow() && (a.ExpiresAt == null || a.ExpiresAt > clock.GetUtcNow())
            && r.Code == "BUSINESS_OWNER" && r.RoleType == RoleType.SYSTEM && r.Status == RoleStatus.ACTIVE
            && r.OwnerScopeType == OwnerScopeType.PLATFORM && r.OwnerScopeId == null
         select a).SingleOrDefaultAsync(ct);
}
