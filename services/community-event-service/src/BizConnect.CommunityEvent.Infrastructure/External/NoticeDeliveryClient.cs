using System.Net.Http.Json;
using BizConnect.CommunityEvent.Application.Features.Notices;
using BizConnect.CommunityEvent.Infrastructure.Messaging;
using Microsoft.Extensions.Configuration;

namespace BizConnect.CommunityEvent.Infrastructure.External;
/// <summary>
/// Raises the ASSOCIATION_NOTICE in-app notification (the Notification service adds the push) through the broker, or
/// the private HTTP endpoint when the broker is off. The batch id is the event id, so Notification drops a retried batch.
/// </summary>
public sealed class NoticeDeliveryClient(IHttpClientFactory clients, IConfiguration config, NotificationBrokerPublisher? broker = null) : INoticeDeliveryClient
{
    public const string Topic = "ASSOCIATION_NOTICE";
    public const string ObjectType = "NOTICE";

    public async Task NotifyAsync(Guid tenant, Guid notice, Guid batch, string title, string body, IReadOnlyList<Guid> accounts, CancellationToken ct)
    {
        if (accounts.Count == 0)
            return;
        var payload = new { EventId = batch, TopicCode = Topic, TenantId = tenant, Title = title, Body = body, ObjectType, ObjectId = notice, RecipientAccountIds = accounts };
        if (broker is not null && await broker.TryPublishAsync(batch, tenant, "IN_APP", payload, ct))
            return;
        using var send = new HttpRequestMessage(HttpMethod.Post, new Uri(NotificationEndpoint(), "api/internal/notifications/in-app"));
        send.Headers.Add("X-Community-Delivery-KeyId", config["NotificationInApp:KeyId"]);
        send.Headers.Add("X-Community-Delivery-Credential", config["NotificationInApp:Credential"]);
        send.Content = JsonContent.Create(payload);
        using var response = await clients.CreateClient(nameof(NoticeDeliveryClient)).SendAsync(send, ct);
        response.EnsureSuccessStatusCode();
    }

    private Uri NotificationEndpoint()
    {
        if (!Uri.TryCreate(config["NotificationInApp:BaseUrl"], UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.AbsolutePath != "/" ||
            uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0 ||
            !string.Equals(uri.Authority, config["NotificationInApp:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
            throw new HttpRequestException();
        return uri;
    }
}
