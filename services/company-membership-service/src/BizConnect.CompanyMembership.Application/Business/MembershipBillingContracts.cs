using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipApprovalInput : VersionCommand
{
    public Guid ApprovedTierId { get; init; }
    [StringLength(2000)] public string? DecisionReason { get; init; }
    public DateTimeOffset? MembershipFeeDueAt { get; init; }
}
public sealed record MembershipApprovalResult(MembershipApplication Application, Membership Membership, string InvoiceProvisioningStatus);
public sealed record MembershipInvoiceResult(Membership Membership, string InvoiceProvisioningStatus);
// Exactly the Billing v1 create contract; never add caller-supplied financial facts.
public sealed record MembershipFeeInvoiceRequestV1(Guid MembershipFeeObligationId, Guid TenantId, Guid CompanyId,
    Guid MembershipTierId, DateTimeOffset DueAt);
public sealed record BillingInvoiceReference(Guid InvoiceId, Guid TenantId, string SourceType, Guid SourceId,
    string PayerType, Guid PayerId, string PayeeType, Guid? PayeeId, DateTimeOffset? DueAt, string? Status = null);
public interface IBillingMembershipFeeClient
{
    Task<int> ApplicableRuleCountAsync(Guid tenantId, Guid tierId, DateTimeOffset at, CancellationToken ct);
    Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct);
    Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct);
}
// Each internal operation receives only its own narrow service scope, never an end-user identity.
public enum BillingCredentialPurpose { ServicePolicyRead, ServiceInvoiceCreate, ServiceInvoiceRead }
public sealed record BillingCallCredential(string Scheme, string Value)
{
    public override string ToString() => "BillingCallCredential [REDACTED]";
}
public interface IBillingCallCredentials
{
    Task<BillingCallCredential> GetAsync(BillingCredentialPurpose purpose, Guid tenantId, CancellationToken ct);
}
public sealed record InvoiceStatusChangedV1(Guid InvoiceId, string SourceType, Guid SourceId, Guid TenantId,
    string PayerType, Guid PayerId, string PayeeType, Guid? PayeeId, string FromStatus, string ToStatus, DateTimeOffset OccurredAt);
// Internal trusted-consumer handoff, NOT an HTTP input or evidence of trust by itself.
// The eventual broker adapter must verify Billing origin before calling HandleVerifiedBillingAsync.
public sealed record BillingInvoiceEvent(Guid EventId, string EventType, int PayloadVersion, string Payload, DateTimeOffset OccurredAt);
public sealed record BillingEventResult(bool Processed, bool Duplicate, string? ErrorCode);
public static class MembershipBillingRules
{
    public const string StatusChanged = "billing.invoice.status_changed.v1";
    public const string FeeRequested = "company.membership.fee_invoice_requested.v1";
    // PostgreSQL timestamptz truncates .NET 100ns ticks to microseconds. Billing's
    // envelope comes from the persisted Outbox instant, while JSON preserves original ticks.
    // Compare UTC microsecond buckets, never a broad clock-skew tolerance.
    public static bool SamePersistedInstant(DateTimeOffset left, DateTimeOffset right) =>
        left.Offset == TimeSpan.Zero && right.Offset == TimeSpan.Zero &&
        left.UtcTicks / TimeSpan.TicksPerMicrosecond == right.UtcTicks / TimeSpan.TicksPerMicrosecond;
    public static bool ActiveCapability(MembershipStatus status) => status == MembershipStatus.ACTIVE;
    public static bool InvoiceStatus(string status) => status is "DRAFT" or "ISSUED" or "OVERDUE" or "PARTIALLY_PAID" or "PAID" or "VOID" or "REFUNDED";
    public static void Correlate(BillingInvoiceReference invoice, MembershipFeeInvoiceRequestV1 request)
    {
        Rules.Require(invoice.InvoiceId != Guid.Empty && invoice.TenantId == request.TenantId &&
            invoice.SourceType == "MEMBERSHIP_FEE" && invoice.SourceId == request.MembershipFeeObligationId &&
            invoice.PayerType == "COMPANY" && invoice.PayerId == request.CompanyId &&
            invoice.PayeeType == "TENANT" && invoice.PayeeId == request.TenantId && invoice.DueAt == request.DueAt,
            409, "BILLING_CORRELATION_CONFLICT");
    }
    public static OutboxMessage Fact(Membership membership, string type, object payload, DateTimeOffset at) => new()
    {
        EventId = Guid.NewGuid(), EventType = type, AggregateType = "Membership", AggregateId = membership.MembershipId,
        PayloadVersion = 1, Payload = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
        OccurredAt = at, Status = OutboxStatus.PENDING
    };
    public static MembershipHistory History(Membership membership, string type, MembershipStatus? from, Guid? actor, DateTimeOffset at, string? reason = null) => new()
    {
        HistoryId = Guid.NewGuid(), MembershipId = membership.MembershipId, EventType = type,
        FromStatus = from, ToStatus = membership.Status, ToTierId = membership.TierId,
        ChangedByAccountId = actor, OccurredAt = at, Reason = reason
    };
}
