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
public sealed class EventAnnouncementClient(CommunityPrivateClient tokens, IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment, NotificationBrokerPublisher? broker = null) : IEventAnnouncementClient
{
    public async Task<IReadOnlyList<Guid>> MemberOwnersAsync(Guid tenant, CancellationToken ct)
    {
        var endpoint = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        var http = clients.CreateClient(nameof(EventAnnouncementClient));
        var accounts = new List<Guid>();
        Guid? after = null;
        for (var page = 1; page <= 100; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(endpoint, $"api/internal/community/tenants/{tenant:D}/member-owner-accounts?page={page}{MemberOwnerCursor.Query(after)}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "company-membership-service"));
            request.Headers.Add("X-Correlation-Id", Guid.NewGuid().ToString("D"));
            using var json = await CommunityHttp.JsonAsync(http, request, ct, maxBytes: 524288) ?? throw new AnnouncementDeliveryException("COMPANY_MEMBER_LOOKUP_UNAVAILABLE");
            var root = json.RootElement;
            if (root.GetProperty("tenantId").GetGuid() != tenant)
                throw new AnnouncementDeliveryException("COMPANY_MEMBER_LOOKUP_INVALID");
            accounts.AddRange(root.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()));
            if (!root.GetProperty("hasMore").GetBoolean())
                break;
            after = MemberOwnerCursor.Next(root);
        }

        return accounts.Where(x => x != Guid.Empty).Distinct().ToArray();
    }

    public async Task NotifyAsync(Guid eventId, EventAnnouncements.PublishedFact fact, string title, string body, Guid[] recipients, CancellationToken ct)
    {
        if (broker is not null && await broker.TryPublishAsync(eventId, fact.TenantId, "IN_APP", new { eventId, topicCode = "EVENT_PUBLISHED", tenantId = fact.TenantId, title, body, objectType = "EVENT", objectId = fact.EventId, recipientAccountIds = recipients }, ct))
            return;
        var key = config["NotificationInApp:KeyId"];
        var credential = config["NotificationInApp:Credential"];
        var authority = config["NotificationInApp:AllowedAuthority"];
        // This check never rejected user-info, query or fragment; kept as it was (see refactor report).
        if (!TrustedEndpoint.TryResolve(config["NotificationInApp:BaseUrl"], authority, new TrustedEndpointOptions
            {
                RejectUserInfo = false,
                RejectQuery = false,
                RejectFragment = false
            }, out var uri) || key is not { Length: > 0 and <= 50 } || credential is not { Length: >= 32 and <= 512 } || credential.Any(char.IsWhiteSpace))
            throw new AnnouncementDeliveryException("NOTIFICATION_NOT_CONFIGURED");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, "/api/internal/notifications/in-app"));
        request.Headers.Add("X-Community-Delivery-KeyId", key);
        request.Headers.Add("X-Community-Delivery-Credential", credential);
        request.Headers.Add("X-Correlation-ID", eventId.ToString("D"));
        request.Content = JsonContent.Create(new { eventId, topicCode = "EVENT_PUBLISHED", tenantId = fact.TenantId, title, body, objectType = "EVENT", objectId = fact.EventId, recipientAccountIds = recipients });
        try
        {
            using var response = await clients.CreateClient(nameof(EventAnnouncementClient)).SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                throw new AnnouncementDeliveryException("NOTIFICATION_REJECTED_" + (int)response.StatusCode);
        }
        catch (HttpRequestException)
        {
            throw new AnnouncementDeliveryException("NOTIFICATION_UNAVAILABLE");
        }
        catch (TaskCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new AnnouncementDeliveryException("NOTIFICATION_TIMEOUT");
        }
    }
}
