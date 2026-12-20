using System.Net.Http.Headers;
using BizConnect.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using BizConnect.CommunityEvent.Infrastructure.Messaging;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Surveys;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Domain.Integration;
using MediatR;
using BizConnect.CommunityEvent.Application.Features.Announcements;

namespace BizConnect.CommunityEvent.Infrastructure.External;
public sealed class LifecycleNotificationClient(IHttpClientFactory clients, IConfiguration config, NotificationBrokerPublisher? broker = null) : ILifecycleNotificationClient
{
    public async Task NotifyAsync(Guid id, CommunityLifecycleNotice notice, Guid[] recipients, CancellationToken ct)
    {
        var title = notice.Heading ?? notice.TopicCode switch
        {
            "VOTING_OPENED" => "Mời tham gia biểu quyết",
            "VOTING_RESULTS_PUBLISHED" => "Đã công bố kết quả biểu quyết",
            "VOTING_UPDATED" => "Cập nhật biểu quyết",
            "SURVEY_UPDATED" => "Cập nhật khảo sát",
            _ => "Đăng ký sự kiện đã được cập nhật"
        };
        if (broker is not null && await broker.TryPublishAsync(id, notice.TenantId, "IN_APP", new { eventId = id, notice.TopicCode, notice.TenantId, title, body = notice.Title, notice.ObjectType, notice.ObjectId, recipientAccountIds = recipients }, ct))
            return;
        if (!TrustedEndpoint.TryResolve(config["NotificationInApp:BaseUrl"], config["NotificationInApp:AllowedAuthority"], TrustedEndpointOptions.HttpsOnly, out var endpoint))
            throw new InvalidOperationException();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "api/internal/notifications/in-app"));
        request.Headers.Add("X-Community-Delivery-KeyId", config["NotificationInApp:KeyId"]);
        request.Headers.Add("X-Community-Delivery-Credential", config["NotificationInApp:Credential"]);
        request.Content = JsonContent.Create(new { eventId = id, notice.TopicCode, notice.TenantId, title, body = notice.Title, notice.ObjectType, notice.ObjectId, recipientAccountIds = recipients });
        using var response = await clients.CreateClient(nameof(LifecycleNotificationClient)).SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}
