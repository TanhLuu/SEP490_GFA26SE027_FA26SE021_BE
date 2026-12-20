using System.Text.Json;
using System.Text.Json.Nodes;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using MediatR;

namespace BizConnect.IAM.Application.Features.Authorization.Commands.CompanyOwnerAccess;

// Sibling of the platform tenant access command. Reuses the Inbox and canonical SYSTEM role machinery.
public sealed class CompanyOwnerAccessCommandHandler(IProvisioningLedger ledger, IProvisioningLookups lookups,
    ISystemRoleAssignmentService roles, TimeProvider clock) : IRequestHandler<CompanyOwnerAccessCommand, CompanyOwnerAccessResult>
{
    private const string EventType = "company.owner-access.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<CompanyOwnerAccessResult> Handle(CompanyOwnerAccessCommand command, CancellationToken ct)
    {
        if (command.CommandId == Guid.Empty || command.AccountId == Guid.Empty || command.CompanyId == Guid.Empty
            || command.LifecycleVersion < 1 || command.Action != "ACTIVATE")
            throw new IamException("INVALID_COMPANY_OWNER_COMMAND");
        return ledger.InLockAsync(async cancel =>
        {
            var payload = JsonSerializer.SerializeToDocument(command, Json);
            var same = await ledger.InboxAsync(command.CommandId, cancel);
            if (same is not null && (same.EventType != EventType || same.ProducerService != "company-membership-service"
                || same.PayloadVersion != 1 || same.AggregateType != "Company" || same.AggregateId != command.CompanyId
                || !JsonNode.DeepEquals(JsonNode.Parse(same.Payload.RootElement.GetRawText()), JsonNode.Parse(payload.RootElement.GetRawText()))))
                throw new IamException("COMMAND_INTEGRITY_VIOLATION", ErrorKind.Conflict);
            var previous = (await ledger.ProcessedForAggregateAsync(EventType, command.CompanyId, cancel))
                .Select(x => x.Payload.Deserialize<CompanyOwnerAccessCommand>(Json)!).ToArray();
            if (previous.Any(x => x.AccountId != command.AccountId))
                throw new IamException("COMPANY_OWNER_CONFLICT", ErrorKind.Conflict);
            var assignment = await lookups.ActiveCompanyOwnerAsync(command.AccountId, command.CompanyId, clock.GetUtcNow(), cancel);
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
                ledger.AddInbox(row);
                await ledger.SaveAsync(cancel);
            }
            assignment = await ledger.WithSavepointAsync(async effects =>
            {
                if (!alreadyApplied)
                {
                    // Respect existing Platform preparations; the account cannot occupy two SYSTEM contexts.
                    var reservations = await ledger.ProcessedForAccountAsync(PlatformTenantAccessCommandHandler.EventType, command.AccountId, effects);
                    if (reservations.Select(x => x.Payload.Deserialize<PlatformTenantAccessCommand>(Json)!)
                        .Where(x => x.AccountId == command.AccountId).GroupBy(x => x.TenantId)
                        .Any(g => g.MaxBy(x => x.LifecycleVersion)!.Action != "REVOKE"))
                        throw new IamException("ADMIN_PREPARATION_ALREADY_RESERVED", ErrorKind.Conflict);
                    await roles.GrantAsync(new(command.AccountId, "BUSINESS_OWNER", ScopeType.COMPANY, command.CompanyId,
                        RoleGrantSourceType.DOMAIN_EVENT, command.CommandId), effects);
                    await ledger.SaveAsync(effects);
                    assignment = await lookups.ActiveCompanyOwnerAsync(command.AccountId, command.CompanyId, clock.GetUtcNow(), effects);
                }
                row.Status = InboxMessageStatus.PROCESSED; row.ProcessedAt = clock.GetUtcNow(); row.LastError = null;
                await ledger.SaveAsync(effects);
                return assignment;
            }, async (failure, recording) =>
            {
                var failed = await ledger.InboxAsync(command.CommandId, recording) ?? throw new InvalidOperationException("Inbox evidence missing.");
                failed.Status = InboxMessageStatus.FAILED; failed.RetryCount++;
                failed.LastError = failure is IamException iamFailure ? iamFailure.Code : "OWNER_PROCESSING_FAILED";
            }, cancel);
            return new CompanyOwnerAccessResult(assignment is null ? "INACTIVE" : "ACTIVE", alreadyApplied, assignment?.AssignmentId);
        }, ct);
    }
}
