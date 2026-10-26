using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Application.Tenants;

/// <summary>Values the association asks the platform to change; null leaves a value as it is.</summary>
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public record TenantChangeRequestInput(
    string Reason,
    string? LegalName = null,
    string? DisplayName = null,
    string? ShortName = null,
    string? ContactEmail = null,
    string? ContactPhone = null,
    string? AddressText = null);

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record TenantChangeRequestUpdate(
    long Version,
    string Reason,
    string? LegalName = null,
    string? DisplayName = null,
    string? ShortName = null,
    string? ContactEmail = null,
    string? ContactPhone = null,
    string? AddressText = null) : TenantChangeRequestInput(Reason, LegalName, DisplayName, ShortName, ContactEmail, ContactPhone, AddressText);

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record TenantChangeVersion(long Version);

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record TenantChangeDecision(long Version, string? Reason = null);

/// <summary>The association's current verified values next to a proposal, so a reviewer sees old → new.</summary>
public sealed record TenantCurrentValues(string LegalName, string DisplayName, string? ShortName, string? ContactEmail,
    string? ContactPhone, string? AddressText, string Status);

public sealed record TenantChangeAttachmentInfo(Guid AttachmentId, string FileName, string ContentType, int Size,
    DateTimeOffset CreatedAt, bool Submitted);

public sealed record TenantChangeRequestView(TenantChangeRequest Request, TenantCurrentValues Current,
    IReadOnlyList<TenantChangeAttachmentInfo> Attachments, string? TenantName = null);

public sealed record TenantChangeAttachmentFile(string FileName, string ContentType, byte[] Content);

public sealed record TenantProfileChangeView(Guid ChangeId, string Field, string? OldValue, string? NewValue, string Source,
    Guid? RequestId, DateTimeOffset ChangedAt);

public static class TenantChangeStatuses
{
    public const string AwaitingTenant = "AWAITING_TENANT", Submitted = "SUBMITTED", Approved = "APPROVED",
        Rejected = "REJECTED", Cancelled = "CANCELLED";
    public static readonly string[] All = [AwaitingTenant, Submitted, Approved, Rejected, Cancelled];
    public static readonly string[] Open = [AwaitingTenant, Submitted];
}
