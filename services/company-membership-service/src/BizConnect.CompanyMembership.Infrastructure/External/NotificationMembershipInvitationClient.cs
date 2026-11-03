using Grpc.Core;
using Grpc.Net.Client;
using BizConnect.Contracts.Notification.V1;
using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Infrastructure.Messaging;
namespace BizConnect.CompanyMembership.Infrastructure.External;
public sealed class NotificationMembershipInvitationClient(HttpClient client, IConfiguration config, IHostEnvironment environment, BizConnect.CompanyMembership.Infrastructure.Messaging.NotificationBrokerPublisher? broker = null) : IMembershipInvitationEmail, IDisposable
{
    public async Task SendAsync(MembershipInvitation invitation, Company company, IReadOnlyList<CompanyOwnerRecipient> owners, CancellationToken ct)
    {
        var key = config["NotificationMembership:KeyId"];
        var credential = config["NotificationMembership:Credential"];
        var authority = config["NotificationMembership:AllowedAuthority"];
        if (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(config["NotificationMembership:BaseUrl"], UriKind.Absolute, out var uri) || uri.Scheme != "https" || !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || key is not { Length: > 0 and <= 50 } || !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') || credential is not { Length: >= 32 and <= 512 } || credential.Any(char.IsWhiteSpace))
            throw new BusinessException(503, "MEMBERSHIP_EMAIL_NOT_CONFIGURED");
        if (!Uri.TryCreate(config["NotificationMembership:WebOrigin"], UriKind.Absolute, out var web) || !(web.Scheme == "https" || environment.IsDevelopment() && web.Scheme == "http" && web.IsLoopback) || web.AbsolutePath != "/" || web.UserInfo.Length != 0 || web.Query.Length != 0 || web.Fragment.Length != 0)
            throw new BusinessException(503, "MEMBERSHIP_EMAIL_NOT_CONFIGURED");
        foreach (var owner in owners.DistinctBy(x => x.AccountId))
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"membership-email:{invitation.InvitationId:D}:{owner.AccountId:D}"));
            var requestId = new Guid(bytes.AsSpan(0, 16));
            if (broker is not null && await broker.TryPublishAsync(requestId, invitation.TenantId, "COMPANY_EMAIL", new { requestId, templateCode = "MEMBERSHIP_INVITATION", recipientAccountId = owner.AccountId, recipientEmail = owner.Email, recipientDisplayName = owner.DisplayName, correlationId = invitation.InvitationId.ToString("D"), templateVariables = new[] { new { name = "displayName", value = owner.DisplayName }, new { name = "companyName", value = company.DisplayName }, new { name = "actionUrl", value = new Uri(web, "business/membership-invitations").AbsoluteUri } } }, ct))
                continue;
            try
            {
                using var channel = GrpcChannel.ForAddress(uri, new GrpcChannelOptions { HttpClient = client, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(client.MaxResponseContentBufferSize, 1048576) });
                var notification = new NotificationEmailService.NotificationEmailServiceClient(channel);
                var headers = new Metadata
                {
                    {
                        "x-company-delivery-keyid",
                        key
                    },
                    {
                        "x-company-delivery-credential",
                        credential
                    },
                    {
                        "x-correlation-id",
                        invitation.InvitationId.ToString("D")
                    }
                };
                var body = new DeliverEmailRequest
                {
                    RequestId = requestId.ToString("D"),
                    TemplateCode = "MEMBERSHIP_INVITATION",
                    RecipientAccountId = owner.AccountId.ToString("D"),
                    RecipientEmail = owner.Email,
                    RecipientDisplayName = owner.DisplayName,
                    CorrelationId = invitation.InvitationId.ToString("D")
                };
                body.TemplateVariables.Add(new EmailVariableItem { Name = "displayName", Value = owner.DisplayName });
                body.TemplateVariables.Add(new EmailVariableItem { Name = "companyName", Value = company.DisplayName });
                body.TemplateVariables.Add(new EmailVariableItem { Name = "actionUrl", Value = new Uri(web, "business/membership-invitations").AbsoluteUri });
                var result = await notification.DeliverMembershipInvitationEmailAsync(body, headers, deadline: DateTime.UtcNow.Add(client.Timeout), cancellationToken: ct);
                Rules.Require(result.RequestId == requestId.ToString("D") && Guid.TryParse(result.DeliveryAttemptId, out var grpcAttempt) && grpcAttempt != Guid.Empty && result.Status is "SENT" or "FAILED" or "PENDING" && result.Accepted == (result.Status == "SENT"), 503, "MEMBERSHIP_EMAIL_INVALID_RESPONSE");
                // A durable SMTP attempt, including FAILED/PENDING, keeps the original idempotency identity.
                continue;
            }
            catch (RpcException transport)when (transport.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
            // Same Company credentials, template, recipient and request identity below.
            }
            catch (RpcException)
            {
                throw new BusinessException(503, "MEMBERSHIP_EMAIL_DELIVERY_REJECTED");
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, "/api/internal/company/membership-invitation-email"));
            request.Headers.Add("X-Company-Delivery-KeyId", key);
            request.Headers.Add("X-Company-Delivery-Credential", credential);
            request.Headers.Add("X-Correlation-ID", invitation.InvitationId.ToString("D"));
            request.Content = JsonContent.Create(new { requestId, templateCode = "MEMBERSHIP_INVITATION", recipientAccountId = owner.AccountId, recipientEmail = owner.Email, recipientDisplayName = owner.DisplayName, correlationId = invitation.InvitationId.ToString("D"), templateVariables = new[] { new { name = "displayName", value = owner.DisplayName }, new { name = "companyName", value = company.DisplayName }, new { name = "actionUrl", value = new Uri(web, "business/membership-invitations").AbsoluteUri } } });
            try
            {
                using var response = await client.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode)
                    throw new BusinessException(503, "MEMBERSHIP_EMAIL_DELIVERY_UNAVAILABLE");
                using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
                Rules.Require(json.RootElement.GetProperty("requestId").GetGuid() == requestId && json.RootElement.GetProperty("deliveryAttemptId").TryGetGuid(out var attempt) && attempt != Guid.Empty, 503, "MEMBERSHIP_EMAIL_INVALID_RESPONSE");
            // A durable failed/uncertain SMTP attempt is not resent under a new identity.
            }
            catch (OperationCanceledException)when (!ct.IsCancellationRequested)
            {
                throw new BusinessException(503, "MEMBERSHIP_EMAIL_TIMEOUT");
            }
            catch (HttpRequestException)
            {
                throw new BusinessException(503, "MEMBERSHIP_EMAIL_DELIVERY_UNAVAILABLE");
            }
            catch (Exception ex)when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
            {
                throw new BusinessException(503, "MEMBERSHIP_EMAIL_INVALID_RESPONSE");
            }
        }
    }

    public void Dispose() => client.Dispose();
}
