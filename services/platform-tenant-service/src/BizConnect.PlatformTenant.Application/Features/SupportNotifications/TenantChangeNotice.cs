using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Application.Features.SupportNotifications;

/// <summary>
/// A verified-information change request was submitted (Super Admins review it) or decided (the association's
/// admins are told). Written in the same transaction as the request change.
/// </summary>
public static class TenantChangeNotice
{
    public const string EventType = "platform.tenant.change_request.notice.v1";
    public const string ObjectType = "TENANT_CHANGE_REQUEST";

    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public sealed record Fact(Guid TenantId, Guid RequestId, string Status);

    public static bool Valid(Fact fact) =>
        fact.TenantId != Guid.Empty && fact.RequestId != Guid.Empty
        && fact.Status is nameof(TenantChangeRequestStatus.SUBMITTED) or nameof(TenantChangeRequestStatus.APPROVED)
            or nameof(TenantChangeRequestStatus.REJECTED) or nameof(TenantChangeRequestStatus.AWAITING_TENANT);

    public static OutboxMessage Create(TenantChangeRequest request, DateTimeOffset now) =>
        OutboxMessageRules.Create(Guid.NewGuid(), EventType, "TenantChangeRequest", request.RequestId, 1,
            JsonSerializer.Serialize(new Fact(request.TenantId, request.RequestId, request.Status.ToString()), Web), now);
}
