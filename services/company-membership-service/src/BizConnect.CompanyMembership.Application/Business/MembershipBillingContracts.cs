using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class MembershipApprovalInput : VersionCommand
{
    [StringLength(2000)] public string? DecisionReason { get; init; }
}
public sealed record MembershipApprovalResult(MembershipApplication Application, Membership Membership, string InvoiceProvisioningStatus);
// Trusted Company-to-Billing contract. Public clients never supply the amount;
// new purchases resolve it from the persisted immutable package version.
/// <summary>Amount is the package version price; a promotion is sent as DiscountAmount (with its name and id) and Billing
/// invoices Amount - DiscountAmount.</summary>
public sealed record MembershipFeeInvoiceRequestV1(Guid MembershipFeeObligationId, Guid TenantId, Guid CompanyId,
    Guid MembershipPackageId, DateTimeOffset DueAt, Guid? PackageVersionId = null, decimal? Amount = null, string? BillingCycle = null,
    decimal? DiscountAmount = null, string? DiscountDescription = null, Guid? PromotionId = null);
public sealed record BillingInvoiceReference(Guid InvoiceId, Guid TenantId, string SourceType, Guid SourceId,
    string PayerType, Guid PayerId, string PayeeType, Guid? PayeeId, DateTimeOffset? DueAt, string? Status = null);
public interface IBillingMembershipFeeClient
{
    Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request, CancellationToken ct);
    Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenantId, Guid obligationId, CancellationToken ct);
    Task CancelAsync(Guid tenantId, Guid obligationId, Guid companyId, string reason, CancellationToken ct) =>
        throw new BusinessException(503, "BILLING_CANCELLATION_UNAVAILABLE");

}
// Each internal operation receives only its own narrow service scope, never an end-user identity.
public enum BillingCredentialPurpose { ServiceInvoiceCreate, ServiceInvoiceRead, ServiceInvoiceCancel }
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
    // PostgreSQL timestamptz truncates .NET 100ns ticks to microseconds. Billing's
    // envelope comes from the persisted Outbox instant, while JSON preserves original ticks.
    // Compare UTC microsecond buckets, never a broad clock-skew tolerance.
    public static bool SamePersistedInstant(DateTimeOffset left, DateTimeOffset right) =>
        left.Offset == TimeSpan.Zero && right.Offset == TimeSpan.Zero &&
        left.UtcTicks / TimeSpan.TicksPerMicrosecond == right.UtcTicks / TimeSpan.TicksPerMicrosecond;
    public static bool ActiveCapability(MembershipStatus status) => status == MembershipStatus.ACTIVE;
    public static bool InvoiceStatus(string status) => status is "DRAFT" or "ISSUED" or "PARTIALLY_PAID" or "PAID" or "VOID";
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
        FromStatus = from, ToStatus = membership.Status, ToPackageId = membership.PackageId,
        ChangedByAccountId = actor, OccurredAt = at, Reason = reason
    };
}
