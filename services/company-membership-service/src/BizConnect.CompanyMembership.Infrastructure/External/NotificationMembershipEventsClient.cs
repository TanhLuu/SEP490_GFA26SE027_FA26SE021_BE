using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Messaging;
namespace BizConnect.CompanyMembership.Infrastructure.External;
/// <summary>
/// Company → Notification producer client (in-app notifications, renewal reminder email). Uses the same
/// externally provisioned Company delivery key for all of them; never an end-user token.
/// </summary>
public sealed class NotificationMembershipEventsClient(HttpClient client, IConfiguration config, IHostEnvironment environment, BizConnect.CompanyMembership.Infrastructure.Messaging.NotificationBrokerPublisher? broker = null) : IMembershipNotificationSender, IDisposable
{
    /// <summary>Notification gives the mail server 30 seconds, so a shorter wait would cancel mail that is about to be sent.</summary>
    public static readonly TimeSpan EmailWait = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(15);

    private (Uri Notification, Uri Web, string Key, string Credential) Settings()
    {
        var key = config["NotificationMembership:KeyId"];
        var credential = config["NotificationMembership:Credential"];
        if (!TrustedEndpoint.TryResolve(config["NotificationMembership:BaseUrl"], config["NotificationMembership:AllowedAuthority"], TrustedEndpointOptions.HttpsOnly, out var uri) || key is not { Length: > 0 and <= 50 } || !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') || credential is not { Length: >= 32 and <= 512 } || credential.Any(char.IsWhiteSpace))
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_NOT_CONFIGURED");
        if (!TrustedEndpoint.TryResolve(config["NotificationMembership:WebOrigin"], null, new TrustedEndpointOptions
            {
                RequireAllowedAuthority = false,
                AllowLocalHttp = true,
                IsDevelopment = environment.IsDevelopment()
            }, out var web))
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_NOT_CONFIGURED");
        return (uri, web, key, credential);
    }

    private async Task<JsonDocument> PostAsync(string path, object body, string correlation, CancellationToken ct, TimeSpan? wait = null)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(wait ?? DefaultWait);
        var(notification, _, key, credential) = Settings();
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(notification, path));
        request.Headers.Add("X-Company-Delivery-KeyId", key);
        request.Headers.Add("X-Company-Delivery-Credential", credential);
        request.Headers.Add("X-Correlation-ID", correlation);
        request.Content = JsonContent.Create(body);
        try
        {
            using var response = await client.SendAsync(request, limit.Token);
            if ((int)response.StatusCode is 400 or 404)
                throw new BusinessException(400, "MEMBERSHIP_NOTIFICATION_REJECTED");
            if (!response.IsSuccessStatusCode)
                throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_UNAVAILABLE");
            return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(limit.Token));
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
                    // The shipped template has no link. A template edited by a platform admin may still use it: Web tells businesses to use the app there.
                    value = new Uri(web, "mobile-app-only").AbsoluteUri
                }
            }
        };
        if (broker is not null && await broker.TryPublishAsync(requestId, BizConnect.Tenancy.TenantData.Current.TenantId, "COMPANY_EMAIL", payload, ct))
            return;
        using var json = await PostAsync("/api/internal/company/membership-invitation-email", payload, requestId.ToString("D"), ct);
        Rules.Require(json.RootElement.TryGetProperty("deliveryAttemptId", out var attempt) && attempt.TryGetGuid(out var value) && value != Guid.Empty, 503, "MEMBERSHIP_NOTIFICATION_INVALID_RESPONSE");
    }

    public async Task<RegistrationEmailOutcome> SendRegistrationEmailAsync(Guid requestId, RegistrationApplicant applicant, string companyName, BusinessRegistrationStatus status, string? reason, CancellationToken ct)
    {
        var variables = new List<object>
        {
            new { name = "displayName", value = Plain(string.IsNullOrWhiteSpace(applicant.DisplayName) ? "bạn" : applicant.DisplayName, 255) },
            new { name = "companyName", value = Plain(companyName, 255) }
        };
        if (status != BusinessRegistrationStatus.APPROVED)
            variables.Add(new { name = "reason", value = Plain(reason ?? "Không có.", 2000) });
        var payload = new
        {
            requestId,
            templateCode = status switch
            {
                BusinessRegistrationStatus.APPROVED => "BUSINESS_REGISTRATION_APPROVED",
                BusinessRegistrationStatus.NEED_MORE_INFO => "BUSINESS_REGISTRATION_MORE_INFO",
                BusinessRegistrationStatus.CANCELLED => "BUSINESS_REGISTRATION_CANCELLED",
                _ => throw new BusinessException(400, "INVALID_MEMBERSHIP_NOTIFICATION_FACT")},
            recipientAccountId = applicant.AccountId,
            recipientEmail = applicant.Email,
            recipientDisplayName = Plain(applicant.DisplayName, 255),
            correlationId = requestId.ToString("D"),
            templateVariables = variables
        };
        // Always a direct call, also with the broker enabled: only the answer tells whether the mail server failed.
        using var json = await PostAsync("/api/internal/company/membership-invitation-email", payload, requestId.ToString("D"), ct, EmailWait);
        if (!json.RootElement.TryGetProperty("deliveryAttemptId", out var attempt) || !attempt.TryGetGuid(out var value) || value == Guid.Empty
            || !json.RootElement.TryGetProperty("code", out var code) || code.ValueKind != JsonValueKind.String)
            throw new BusinessException(503, "MEMBERSHIP_NOTIFICATION_INVALID_RESPONSE");
        switch (code.GetString())
        {
            case "SMTP_ACCEPTED":
                return RegistrationEmailOutcome.Sent;
            case "EMAIL_DELIVERY_IN_PROGRESS":
                throw new BusinessException(503, "EMAIL_DELIVERY_IN_PROGRESS");
            case "SMTP_MESSAGE_REJECTED": // The mail server refused this address or message for good.
                throw new BusinessException(400, "SMTP_MESSAGE_REJECTED");
            default: // Every other code is a failure that a later attempt may overcome.
                return json.RootElement.TryGetProperty("replayed", out var replayed) && replayed.ValueKind == JsonValueKind.False ? RegistrationEmailOutcome.Failed : RegistrationEmailOutcome.FailedEarlier;
        }
    }

    /// <summary>People's text as an email variable: one line, and never read as a template placeholder.</summary>
    private static string Plain(string value, int max)
    {
        var text = new string(value.Trim().Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Replace("{{", "{ {").Replace("}}", "} }");
        return text.Length <= max ? text : text[..max];
    }

    public void Dispose() => client.Dispose();
}
