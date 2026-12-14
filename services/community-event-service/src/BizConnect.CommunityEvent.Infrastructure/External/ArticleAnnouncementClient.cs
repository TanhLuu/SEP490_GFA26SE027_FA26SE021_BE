using System.Net.Http.Headers;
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
public sealed class ArticleAnnouncementClient(CommunityPrivateClient tokens, IHttpClientFactory clients, IConfiguration config, IHostEnvironment environment, NotificationBrokerPublisher? broker = null) : IArticleAnnouncementClient
{
    public async Task<(bool HasMore, Guid? NextAfter)> DeliverPageAsync(Guid tenant, Guid articleId, string title, string body, Guid original, int page, Guid? after, CancellationToken ct)
    {
        var company = CommunityHttp.Endpoint(config, environment, "CompanyMembership");
        var notification = broker?.Enabled == true ? null : NotificationEndpoint();
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(company, $"api/internal/community/tenants/{tenant:D}/member-owner-accounts?page={page}{MemberOwnerCursor.Query(after)}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.CreateMachineToken(tenant, "company-membership-service"));
            using var json = await CommunityHttp.JsonAsync(clients.CreateClient(nameof(ArticleAnnouncementClient)), request, ct, maxBytes: 524288) ?? throw new HttpRequestException();
            if (json.RootElement.GetProperty("tenantId").GetGuid() != tenant)
                throw new HttpRequestException();
            var ids = json.RootElement.GetProperty("accountIds").EnumerateArray().Select(x => x.GetGuid()).Distinct().ToArray();
            if (ids.Length > 1000 || ids.Any(x => x == Guid.Empty))
                throw new HttpRequestException();
            if (ids.Length > 0 && !(broker is not null && await broker.TryPublishAsync(BatchId(original, page), tenant, "IN_APP", new { EventId = BatchId(original, page), TopicCode = "ARTICLE_PUBLISHED", TenantId = tenant, Title = title, Body = body, ObjectType = "ARTICLE", ObjectId = articleId, RecipientAccountIds = ids }, ct)))
            {
                using var send = new HttpRequestMessage(HttpMethod.Post, new Uri(notification!, "api/internal/notifications/in-app"));
                send.Headers.Add("X-Community-Delivery-KeyId", config["NotificationInApp:KeyId"]);
                send.Headers.Add("X-Community-Delivery-Credential", config["NotificationInApp:Credential"]);
                send.Content = JsonContent.Create(new { EventId = BatchId(original, page), TopicCode = "ARTICLE_PUBLISHED", TenantId = tenant, Title = title, Body = body, ObjectType = "ARTICLE", ObjectId = articleId, RecipientAccountIds = ids });
                using var response = await clients.CreateClient(nameof(ArticleAnnouncementClient)).SendAsync(send, ct);
                response.EnsureSuccessStatusCode();
            }

            return (json.RootElement.GetProperty("hasMore").GetBoolean(), MemberOwnerCursor.Next(json.RootElement));
        }
    }

    private Uri NotificationEndpoint()
    {
        if (!Uri.TryCreate(config["NotificationInApp:BaseUrl"], UriKind.Absolute, out var uri) || uri.Scheme != "https" || uri.AbsolutePath != "/" || uri.UserInfo.Length > 0 || uri.Query.Length > 0 || uri.Fragment.Length > 0 || !string.Equals(uri.Authority, config["NotificationInApp:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
            throw new HttpRequestException();
        return uri;
    }

    public static Guid BatchId(Guid eventId, int page) => new(SHA256.HashData(Encoding.UTF8.GetBytes($"community-article:{eventId:D}:{page}")).AsSpan(0, 16));
}
