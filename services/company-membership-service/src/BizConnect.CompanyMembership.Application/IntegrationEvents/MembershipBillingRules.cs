using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public static class MembershipBillingRules
{
    public const string StatusChanged = "billing.invoice.status_changed.v1";
    // PostgreSQL timestamptz truncates .NET 100ns ticks to microseconds. Billing's
    // envelope comes from the persisted Outbox instant, while JSON preserves original ticks.
    // Compare UTC microsecond buckets, never a broad clock-skew tolerance.
    public static bool SamePersistedInstant(DateTimeOffset left, DateTimeOffset right) => left.Offset == TimeSpan.Zero && right.Offset == TimeSpan.Zero && left.UtcTicks / TimeSpan.TicksPerMicrosecond == right.UtcTicks / TimeSpan.TicksPerMicrosecond;
    public static bool ActiveCapability(MembershipStatus status) => status == MembershipStatus.ACTIVE;
    public static bool InvoiceStatus(string status) => status is "DRAFT" or "ISSUED" or "PAID" or "VOID";
    public static void Correlate(BillingInvoiceReference invoice, MembershipFeeInvoiceRequestV1 request)
    {
        Rules.Require(invoice.InvoiceId != Guid.Empty && invoice.TenantId == request.TenantId && invoice.SourceType == "MEMBERSHIP_FEE" && invoice.SourceId == request.MembershipFeeObligationId && invoice.PayerType == "COMPANY" && invoice.PayerId == request.CompanyId && invoice.PayeeType == "TENANT" && invoice.PayeeId == request.TenantId && invoice.DueAt == request.DueAt, 409, "BILLING_CORRELATION_CONFLICT");
    }

    public static OutboxMessage Fact(Membership membership, string type, object payload, DateTimeOffset at) => new()
    {
        EventId = Guid.NewGuid(),
        EventType = type,
        AggregateType = "Membership",
        AggregateId = membership.MembershipId,
        PayloadVersion = 1,
        Payload = JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)),
        OccurredAt = at,
        Status = OutboxStatus.PENDING
    };
    public static MembershipHistory History(Membership membership, string type, MembershipStatus? from, Guid? actor, DateTimeOffset at, string? reason = null) => new()
    {
        HistoryId = Guid.NewGuid(),
        MembershipId = membership.MembershipId,
        EventType = type,
        FromStatus = from,
        ToStatus = membership.Status,
        ToPackageId = membership.PackageId,
        ChangedByAccountId = actor,
        OccurredAt = at,
        Reason = reason
    };
}
