using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.SupportRequests;
public static class SupportRules
{
    public const string NoticeEvent = "platform.support.notification.v1";
    public static SupportRequestResponse View(SupportRequestData data) => View(data.Request) with { RecipientName = data.RecipientName };
    public static SupportRequestListItemResponse ListItem(SupportRequest row) => new(row.SupportRequestId, row.TenantId, row.Subject, row.Status, row.CreatedAt, row.ResolvedAt, row.RequesterCompanyId, row.RecipientTenantId, null);
    public static SupportRequestResponse View(SupportRequest row) => new(row.SupportRequestId, row.TenantId, row.RequesterAccountId, row.Subject, row.Description, row.Status, row.CreatedAt, row.ResolvedAt, row.Version, row.ResolutionText, row.RequesterCompanyId, row.RecipientTenantId);
    public static string InputHash(string role, string action, string body, Guid[] ids) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { role, action, body, ids })))).ToLowerInvariant();
    /// <summary>Resolution note used when the receiver ends a request without writing one.</summary>
    public const string DefaultResolution = "Yêu cầu đã được đánh dấu là đã giải quyết.";

    public static (SupportMessage Message, OutboxMessage Notice) Activity(SupportRequest request, Guid? actor, string role, string kind, string body, DateTimeOffset now, Guid? clientId = null, string? hash = null)
    {
        var message = new SupportMessage
        {
            MessageId = Guid.NewGuid(),
            SupportRequestId = request.SupportRequestId,
            AuthorAccountId = actor,
            AuthorRole = Enum.Parse<SupportAuthorRole>(role),
            Kind = Enum.Parse<SupportMessageKind>(kind),
            Body = body,
            CreatedAt = now,
            ClientRequestId = clientId,
            InputHash = hash
        };
        var notice = OutboxMessageRules.Create(message.MessageId, NoticeEvent, "SupportRequest", request.SupportRequestId, 1, JsonSerializer.Serialize(new { request.TenantId, RequestId = request.SupportRequestId, MessageId = message.MessageId, // Side to notify: the platform for requester activity, otherwise the requester side.
 Side = request.RecipientTenantId is not null ? (role == "BUSINESS" ? "AA_RECEIVER" : "BUSINESS") : (role is "AA" or "BUSINESS" ? "SA" : "AA"), request.RecipientTenantId, CompanyId = request.RequesterCompanyId, request.RequesterAccountId }), now);
        return (message, notice);
    }
}
