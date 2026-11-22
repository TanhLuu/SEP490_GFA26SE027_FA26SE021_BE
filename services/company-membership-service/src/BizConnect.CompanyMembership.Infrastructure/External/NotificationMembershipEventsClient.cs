using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Infrastructure.Messaging;
namespace BizConnect.CompanyMembership.Infrastructure.External;
/// <summary>
/// Company → Notification producer client (in-app notifications, renewal reminder email). Uses the same
/// externally provisioned Company delivery key as membership invitation email; never an end-user token.
/// </summary>
public sealed class NotificationMembershipEventsClient(HttpClient client, IConfiguration config, IHostEnvironment environment, BizConnect.CompanyMembership.Infrastructure.Messaging.NotificationBrokerPublisher? broker = null) : IMembershipNotificationSender, IDisposable
{
    private (Uri Notification, Uri Web, string Key, string Credential) Settings()
    {
        var key = config["NotificationMembership:KeyId"];
        var credential = config["NotificationMembership:Credential"];
        var authority = config["NotificationMembership:AllowedAuthority"];
        if (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(config["NotificationMembership:BaseUrl"], UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || key is not { Length: > 0 and <= 50 } || !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') || credential is not { Length: >= 32 and <= 512 } || credential.Any(char.IsWhiteSpace))
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_NOT_CONFIGURED");
        if (!Uri.TryCreate(config["NotificationMembership:WebOrigin"], UriKind.Absolute, out var web) || !(web.Scheme == "https" || environment.IsDevelopment() && web.Scheme == "http" && web.IsLoopback) || web.AbsolutePath != "/" || web.UserInfo.Length != 0 || web.Query.Length != 0 || web.Fragment.Length != 0)
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_NOT_CONFIGURED");
        return (uri, web, key, credential);
    }

    private async Task<JsonDocument> PostAsync(string path, object body, string correlation, CancellationToken ct)
    {
        var(notification, _, key, credential) = Settings();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(notification, path));
        request.Headers.Add("X-Company-Delivery-KeyId", key);
        request.Headers.Add("X-Company-Delivery-Credential", credential);
        request.Headers.Add("X-Correlation-ID", correlation);
        request.Content = JsonContent.Create(body);
        try
        {
            using var response = await client.SendAsync(request, ct);
            if ((int)response.StatusCode is 400 or 404)
                throw new BusinessException(400, "MEMBERSHIP_NOTIFICATION_REJECTED");
            if (!response.IsSuccessStatusCode)
                throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_UNAVAILABLE");
            return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
        }
        catch (OperationCanceledException)when (!ct.IsCancellationRequested)
        {
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_TIMEOUT");
        }
        catch (HttpRequestException)
        {
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_UNAVAILABLE");
        }
        catch (JsonException)
        {
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_INVALID_RESPONSE");
        }
    }

    public async Task SendInAppAsync(InAppNotice notice, CancellationToken ct)
    {
        var payload = new
        {
            eventId = notice.EventId,
            topicCode = notice.TopicCode,
            tenantId = notice.TenantId,
            title = notice.Title,
            body = notice.Body,
            objectType = notice.ObjectType,
            objectId = notice.ObjectId,
            recipientAccountIds = notice.RecipientAccountIds
        };
        if (broker is not null && await broker.TryPublishAsync(notice.EventId, notice.TenantId, "IN_APP", payload, ct))
            return;
        using var json = await PostAsync("/api/internal/notifications/in-app", payload, notice.EventId.ToString("D"), ct);
        Rules.Require(json.RootElement.TryGetProperty("notificationId", out var id) && id.TryGetGuid(out var created) && created != Guid.Empty, 503, "MEMBERSHIP_NOTIFICATION_INVALID_RESPONSE");
    }

    public async Task SendRenewalEmailAsync(Guid requestId, CompanyOwnerRecipient owner, string companyName, DateTimeOffset endsAt, CancellationToken ct)
    {
        var web = Settings().Web;
        var payload = new
        {
            requestId,
            templateCode = "MEMBERSHIP_RENEWAL_REMINDER",
            recipientAccountId = owner.AccountId,
            recipientEmail = owner.Email,
            recipientDisplayName = owner.DisplayName,
            correlationId = requestId.ToString("D"),
            templateVariables = new[]
            {
                new
                {
                    name = "displayName",
                    value = owner.DisplayName
                },
                new
                {
                    name = "companyName",
                    value = companyName
                },
                new
                {
                    name = "expiresAt",
                    value = MembershipNotifications.Display(endsAt)
                },
                new
                {
                    name = "actionUrl",
                    value = new Uri(web, "business/memberships").AbsoluteUri
                }
            }
        };
        if (broker is not null && await broker.TryPublishAsync(requestId, BizConnect.Tenancy.TenantData.Current.TenantId, "COMPANY_EMAIL", payload, ct))
            return;
        using var json = await PostAsync("/api/internal/company/membership-invitation-email", payload, requestId.ToString("D"), ct);
        Rules.Require(json.RootElement.TryGetProperty("deliveryAttemptId", out var attempt) && attempt.TryGetGuid(out var value) && value != Guid.Empty, 503, "MEMBERSHIP_NOTIFICATION_INVALID_RESPONSE");
    }

    public void Dispose() => client.Dispose();
}
