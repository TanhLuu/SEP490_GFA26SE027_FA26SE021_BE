using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
/// <summary>

/// Membership facts for Business Owners and association admins (in-app, and email for renewal reminders).

/// The facts are written to the Company outbox in the same transaction as the state change.

/// </summary>
public static class MembershipNotifications
{
    public const string StatusChanged = "company.membership.status_changed.v1";
    public const string Created = "company.membership.created.v1";
    public const string Activated = "company.membership.activated.v1";
    public const string Expired = "company.membership.expired.v1";
    public const string JoinRejectedEvent = "company.membership.join_rejected.v1";
    public const string JoinRequestedEvent = "company.membership.join_requested.v1";
    public const string RenewalDue = "company.membership.renewal_due.v1";
    public const string CompanyStatusChanged = "company.status_changed.v1";
    public const string VerificationUpdated = "company.verification_updated.v1";
    public const string RegistrationDecided = "company.registration_decided.v1";
    public static readonly string[] EventTypes = [Created, Activated, Expired, JoinRequestedEvent, JoinRejectedEvent, RenewalDue, StatusChanged, CompanyStatusChanged, VerificationUpdated, RegistrationDecided];
    /// <summary>A verification case needs the owner's attention or was decided. Action: REQUESTED, MORE_INFO, APPROVED,

    /// REJECTED, CANCELLED, EXPIRED (an optional request closed at its deadline) or DUE_SOON. A given key makes the message idempotent (scanner reminders).</summary>
    public static OutboxMessage Verification(CompanyVerificationCase item, string action, DateTimeOffset at, string? key = null, string? reason = null) => new()
    {
        EventId = key is null ? Guid.NewGuid() : DeterministicId(key),
        EventType = VerificationUpdated,
        AggregateType = "CompanyVerificationCase",
        AggregateId = item.CaseId,
        PayloadVersion = 1,
        OccurredAt = at,
        Status = OutboxStatus.PENDING,
        Payload = JsonSerializer.Serialize(new { item.CaseId, item.CompanyId, Kind = item.Kind.ToString(), Action = action, Reason = reason ?? item.DecisionReason, item.DueAt }, Json)
    };
    /// <summary>The platform suspended or restored the company; told to its owners whatever association they belong to.</summary>
    public static OutboxMessage CompanyStatus(Company company, DateTimeOffset at) => new()
    {
        EventId = Guid.NewGuid(),
        EventType = CompanyStatusChanged,
        AggregateType = "Company",
        AggregateId = company.CompanyId,
        PayloadVersion = 1,
        OccurredAt = at,
        Status = OutboxStatus.PENDING,
        Payload = JsonSerializer.Serialize(new { company.CompanyId, Status = company.Status.ToString(), Reason = company.StatusReason }, Json)
    };
    /// <summary>The platform approved, returned or cancelled a registration; told to the applicant's verified account e-mail.</summary>
    public static OutboxMessage Registration(BusinessRegistration registration, DateTimeOffset at) => new()
    {
        EventId = Guid.NewGuid(),
        EventType = RegistrationDecided,
        AggregateType = "BusinessRegistration",
        AggregateId = registration.RegistrationId,
        PayloadVersion = 1,
        OccurredAt = at,
        Status = OutboxStatus.PENDING,
        Payload = JsonSerializer.Serialize(new { registration.RegistrationId, registration.CompanyId, registration.ApplicantAccountId, Status = registration.Status.ToString(), Reason = registration.DecisionReason }, Json)
    };
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    /// <summary>A company asks to join; told to the association's administrators, who have 30 days to decide.</summary>
    public static OutboxMessage JoinRequested(MembershipApplication application, DateTimeOffset at) => Join(JoinRequestedEvent, application, at);
    public static OutboxMessage JoinRejected(MembershipApplication application, DateTimeOffset at) => Join(JoinRejectedEvent, application, at);
    private static OutboxMessage Join(string type, MembershipApplication application, DateTimeOffset at) => new()
    {
        EventId = Guid.NewGuid(),
        EventType = type,
        AggregateType = "MembershipApplication",
        AggregateId = application.ApplicationId,
        PayloadVersion = 1,
        OccurredAt = at,
        Status = OutboxStatus.PENDING,
        Payload = JsonSerializer.Serialize(new { application.ApplicationId, application.TenantId, application.CompanyId }, Json)
    };
    /// <summary>Deterministic id: re-scanning the same term and threshold never queues a second reminder.</summary>
    public static OutboxMessage RenewalReminder(Membership member, TimeSpan threshold, DateTimeOffset at)
    {
        var key = $"renewal-due:{member.MembershipId:D}:{member.EndsAt!.Value.UtcTicks}:{(int)threshold.TotalHours}";
        return new()
        {
            EventId = DeterministicId(key),
            EventType = RenewalDue,
            AggregateType = "Membership",
            AggregateId = member.MembershipId,
            PayloadVersion = 1,
            OccurredAt = at,
            Status = OutboxStatus.PENDING,
            Payload = JsonSerializer.Serialize(new { member.MembershipId, member.TenantId, member.CompanyId, member.EndsAt }, Json)
        };
    }

    public static Guid DeterministicId(string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes("bizconnect-company-notification:" + key));
        hash[6] = (byte)((hash[6] & 0x0F) | 0x50);
        hash[8] = (byte)((hash[8] & 0x3F) | 0x80);
        return new Guid(hash.AsSpan(0, 16));
    }

    /// <summary>Display time for Vietnamese Business Owners.</summary>
    public static string Display(DateTimeOffset value) => value.ToOffset(VietnamOffset).ToString("HH:mm 'ngày' dd/MM/yyyy", CultureInfo.InvariantCulture);
}
