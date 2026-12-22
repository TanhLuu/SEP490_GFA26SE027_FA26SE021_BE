using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;

namespace BizConnect.PlatformTenant.Application.Features.SupportNotifications;
/// <summary>Tells the Super Admins that a package payment arrived but could not be applied to its term.</summary>
public static class PaymentReviewNotice
{
    public const string EventType = "platform.subscription.payment_review.v1";
    public sealed record Fact(Guid TenantId, Guid PaymentEventId);

    public static OutboxMessage Create(Guid tenantId, Guid paymentEventId, DateTimeOffset now) => OutboxMessageRules.Create(Guid.NewGuid(), EventType, "Tenant", tenantId, 1,
        JsonSerializer.Serialize(new Fact(tenantId, paymentEventId), new JsonSerializerOptions(JsonSerializerDefaults.Web)), now);
}
