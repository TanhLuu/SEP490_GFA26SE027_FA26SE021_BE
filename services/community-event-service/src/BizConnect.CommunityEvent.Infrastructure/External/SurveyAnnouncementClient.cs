using BizConnect.CommunityEvent.Domain.Surveys;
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
public sealed class SurveyAnnouncementClient(IHttpClientFactory clients, IConfiguration config, NotificationBrokerPublisher? broker = null) : ISurveyAnnouncementClient
{
    public async Task NotifyAsync(Guid eventId, Survey survey, Guid[] recipients, CancellationToken ct)
    {
        if (broker is not null && await broker.TryPublishAsync(eventId, survey.TenantId, "IN_APP", new { eventId, topicCode = "SURVEY_OPENED", survey.TenantId, title = "Khảo sát mới của hiệp hội", body = $"Mời doanh nghiệp tham gia khảo sát: {survey.Title}", objectType = "SURVEY", objectId = survey.SurveyId, recipientAccountIds = recipients }, ct))
            return;
        if (!Uri.TryCreate(config["NotificationInApp:BaseUrl"], UriKind.Absolute, out var endpoint) || endpoint.Scheme != "https" || endpoint.AbsolutePath != "/" || endpoint.UserInfo.Length > 0 || endpoint.Query.Length > 0 || endpoint.Fragment.Length > 0 || !string.Equals(endpoint.Authority, config["NotificationInApp:AllowedAuthority"], StringComparison.OrdinalIgnoreCase))
            throw new ExternalDependencyUnavailableException();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(endpoint, "api/internal/notifications/in-app"));
        request.Headers.Add("X-Community-Delivery-KeyId", config["NotificationInApp:KeyId"]);
        request.Headers.Add("X-Community-Delivery-Credential", config["NotificationInApp:Credential"]);
        request.Content = JsonContent.Create(new { eventId, topicCode = "SURVEY_OPENED", tenantId = survey.TenantId, title = "Khảo sát mới của hiệp hội", body = $"Mời doanh nghiệp tham gia khảo sát: {survey.Title}", objectType = "SURVEY", objectId = survey.SurveyId, recipientAccountIds = recipients });
        using var response = await clients.CreateClient(nameof(SurveyAnnouncementClient)).SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }
}
