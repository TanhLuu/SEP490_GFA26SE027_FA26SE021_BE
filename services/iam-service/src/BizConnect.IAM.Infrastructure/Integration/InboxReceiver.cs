using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.IAM.Infrastructure.Integration;

/// <summary>Atomic, allowlisted ingress for authenticated service adapters, never a public HTTP receiver.</summary>
/// <remarks>The RBAC transaction lock also serializes first delivery when no Inbox row exists yet.
/// A savepoint rolls back role/session/outbox effects before recording a safe failure. Same-ID payload changes
/// are integrity violations even when a previous attempt failed. Successfully processed events never run twice.</remarks>
public sealed class InboxReceiver(IAMDbContext db, ISystemRoleAssignmentService roles, MessagingOptions options,
    IntegrationContext context, TimeProvider clock) : IIntegrationEventReceiver
{
    public async Task<InboxResult> ReceiveAsync(IntegrationEnvelope envelope, string authenticatedProducer, CancellationToken ct = default)
    {
        var command = Validate(envelope, authenticatedProducer);
        // PostgreSQL timestamptz stores microseconds, whereas .NET clocks can include 100ns ticks.
        // Compare the persisted precision so redelivery of the identical envelope is not falsely rejected.
        var occurredAt = new DateTimeOffset(envelope.OccurredAt.Ticks - envelope.OccurredAt.Ticks % 10, TimeSpan.Zero);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await AuthorizationStore.LockAsync(db, ct);
        var row = await db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == envelope.EventId, ct);
        if (row is not null)
        {
            if (row.EventType != envelope.EventType || row.ProducerService != envelope.ProducerService
                || row.PayloadVersion != envelope.PayloadVersion || row.AggregateType != envelope.AggregateType
                || row.AggregateId != envelope.AggregateId || row.OccurredAt != occurredAt
                || !JsonNode.DeepEquals(JsonNode.Parse(row.Payload.RootElement.GetRawText()), JsonNode.Parse(envelope.Payload.GetRawText())))
                throw new IamException("EVENT_INTEGRITY_VIOLATION", ErrorKind.Conflict);
            if (row.Status == InboxMessageStatus.PROCESSED) return InboxResult.Duplicate;
            if (row.RetryCount >= options.MaxRetryCount) return InboxResult.Exhausted;
        }
        else
        {
            row = new InboxMessage { EventId = envelope.EventId, EventType = envelope.EventType,
                ProducerService = envelope.ProducerService, PayloadVersion = envelope.PayloadVersion,
                AggregateType = envelope.AggregateType, AggregateId = envelope.AggregateId,
                Payload = JsonDocument.Parse(envelope.Payload.GetRawText()), OccurredAt = occurredAt,
                ReceivedAt = clock.GetUtcNow(), Status = InboxMessageStatus.PENDING };
            db.InboxMessages.Add(row);
            await db.SaveChangesAsync(ct);
        }
        await tx.CreateSavepointAsync("inbox_effects", ct);
        var previousCorrelation = context.CorrelationId; var previousCause = context.CausationId;
        context.CorrelationId = envelope.CorrelationId; context.CausationId = envelope.EventId;
        try
        {
            if (command.Grant)
                await roles.GrantAsync(new(command.AccountId, command.Role, command.Scope, command.ScopeId,
                    RoleGrantSourceType.DOMAIN_EVENT, envelope.EventId), ct);
            else
            {
                // Both external target UUID and canonical role are required; another tenant/company stays untouched.
                var assignment = await (from a in db.AccountRoleAssignments
                    join r in db.Roles on a.RoleId equals r.RoleId
                    where a.AccountId == command.AccountId && a.TargetScopeType == command.Scope && a.TargetScopeId == command.ScopeId
                        && a.Status == RoleAssignmentStatus.ACTIVE && r.Code == command.Role && r.RoleType == RoleType.SYSTEM
                        && r.OwnerScopeType == OwnerScopeType.PLATFORM && r.OwnerScopeId == null
                    select a).SingleOrDefaultAsync(ct);
                if (assignment is not null)
                    await roles.RevokeAsync(assignment.AssignmentId, RoleGrantSourceType.DOMAIN_EVENT, "DOMAIN_ACCESS_REVOKED", ct);
            }
            row.Status = InboxMessageStatus.PROCESSED; row.ProcessedAt = clock.GetUtcNow(); row.LastError = null;
            await db.SaveChangesAsync(ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception)
        {
            await tx.RollbackToSavepointAsync("inbox_effects", ct);
            db.ChangeTracker.Clear();
            row = await db.InboxMessages.SingleAsync(x => x.EventId == envelope.EventId, ct);
            row.Status = InboxMessageStatus.FAILED; row.RetryCount++; row.LastError = "EVENT_PROCESSING_FAILED";
            await db.SaveChangesAsync(ct);
        }
        finally { context.CorrelationId = previousCorrelation; context.CausationId = previousCause; }
        await tx.CommitAsync(ct);
        var result = row.Status == InboxMessageStatus.PROCESSED ? InboxResult.Processed : InboxResult.Failed;
        db.ChangeTracker.Clear();
        return result;
    }

    private Command Validate(IntegrationEnvelope e, string authenticatedProducer)
    {
        var association = e.EventType is "AssociationAdminAccessGrantedV1" or "AssociationAdminAccessRevokedV1";
        var business = e.EventType is "BusinessOwnerAccessGrantedV1" or "BusinessOwnerAccessRevokedV1";
        var producer = association ? "platform-tenant-service" : "company-membership-service";
        if ((!association && !business) || e.PayloadVersion != 1 || e.ProducerService != producer || authenticatedProducer != producer)
            throw new IamException("UNTRUSTED_EVENT", ErrorKind.Forbidden);
        if (e.EventId == Guid.Empty || e.OccurredAt == default || e.OccurredAt.Offset != TimeSpan.Zero || !IntegrationContext.IsSafe(e.CorrelationId)
            || e.AggregateType?.Length > 100 || e.Payload.ValueKind != JsonValueKind.Object
            || Encoding.UTF8.GetByteCount(e.Payload.GetRawText()) > options.MaxPayloadBytes)
            throw new IamException("INVALID_EVENT");
        // Exact field allowlists forbid arbitrary role/scope/permission commands, duplicate JSON keys, and v2 best effort.
        var properties = e.Payload.EnumerateObject().ToArray();
        var scopeField = association ? "tenantId" : "companyId";
        if (properties.Length != 2 || properties.Count(p => p.Name == "accountId") != 1 || properties.Count(p => p.Name == scopeField) != 1
            || e.Payload.GetProperty("accountId").ValueKind != JsonValueKind.String || e.Payload.GetProperty(scopeField).ValueKind != JsonValueKind.String
            || !e.Payload.GetProperty("accountId").TryGetGuid(out var account) || account == Guid.Empty
            || !e.Payload.GetProperty(scopeField).TryGetGuid(out var scope) || scope == Guid.Empty)
            throw new IamException("INVALID_EVENT_PAYLOAD");
        return new(account, scope, association ? "ASSOCIATION_ADMIN" : "BUSINESS_OWNER",
            association ? ScopeType.TENANT : ScopeType.COMPANY, e.EventType.EndsWith("GrantedV1", StringComparison.Ordinal));
    }
    private sealed record Command(Guid AccountId, Guid ScopeId, string Role, ScopeType Scope, bool Grant);
}
