using System.Net.Http.Json;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
namespace BizConnect.CompanyMembership.Infrastructure.Business;
public sealed class NotificationMembershipInvitationClient(HttpClient client, IConfiguration config, IHostEnvironment environment) : IMembershipInvitationEmail, IDisposable
{
    public async Task SendAsync(MembershipInvitation invitation, Company company, IReadOnlyList<CompanyOwnerRecipient> owners, CancellationToken ct)
    {
        var key = config["NotificationMembership:KeyId"]; var credential = config["NotificationMembership:Credential"];
        var authority = config["NotificationMembership:AllowedAuthority"];
        if (string.IsNullOrWhiteSpace(authority) || !Uri.TryCreate(config["NotificationMembership:BaseUrl"], UriKind.Absolute, out var uri) ||
            uri.Scheme != "https" || !string.Equals(uri.Authority, authority, StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath != "/" ||
            uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 || key is not { Length: > 0 and <= 50 } ||
            !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') || credential is not { Length: >= 32 and <= 512 } || credential.Any(char.IsWhiteSpace))
            throw new BusinessException(503, "MEMBERSHIP_EMAIL_NOT_CONFIGURED");
        if (!Uri.TryCreate(config["NotificationMembership:WebOrigin"], UriKind.Absolute, out var web) ||
            !(web.Scheme == "https" || environment.IsDevelopment() && web.Scheme == "http" && web.IsLoopback) ||
            web.AbsolutePath != "/" || web.UserInfo.Length != 0 || web.Query.Length != 0 || web.Fragment.Length != 0)
            throw new BusinessException(503, "MEMBERSHIP_EMAIL_NOT_CONFIGURED");
        foreach (var owner in owners.DistinctBy(x => x.AccountId))
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"membership-email:{invitation.InvitationId:D}:{owner.AccountId:D}"));
            var requestId = new Guid(bytes.AsSpan(0, 16));
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(uri, "/api/internal/company/membership-invitation-email"));
            request.Headers.Add("X-Company-Delivery-KeyId", key); request.Headers.Add("X-Company-Delivery-Credential", credential);
            request.Headers.Add("X-Correlation-ID", invitation.InvitationId.ToString("D"));
            request.Content = JsonContent.Create(new { requestId, templateCode = "MEMBERSHIP_INVITATION", locale = "vi-VN",
                recipientAccountId = owner.AccountId, recipientEmail = owner.Email, recipientDisplayName = owner.DisplayName,
                correlationId = invitation.InvitationId.ToString("D"), templateVariables = new[] {
                    new { name = "displayName", value = owner.DisplayName }, new { name = "companyName", value = company.DisplayName },
                    new { name = "actionUrl", value = new Uri(web, "business/membership-invitations").AbsoluteUri } } });
            try
            {
                using var response = await client.SendAsync(request, ct);
                if (!response.IsSuccessStatusCode) throw new BusinessException(503, "MEMBERSHIP_EMAIL_DELIVERY_UNAVAILABLE");
                using var json = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(ct));
                Rules.Require(json.RootElement.GetProperty("requestId").GetGuid() == requestId &&
                    json.RootElement.GetProperty("deliveryAttemptId").TryGetGuid(out var attempt) && attempt != Guid.Empty, 503, "MEMBERSHIP_EMAIL_INVALID_RESPONSE");
                // A durable failed/uncertain SMTP attempt is not resent under a new identity.
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new BusinessException(503, "MEMBERSHIP_EMAIL_TIMEOUT"); }
            catch (HttpRequestException) { throw new BusinessException(503, "MEMBERSHIP_EMAIL_DELIVERY_UNAVAILABLE"); }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
            { throw new BusinessException(503, "MEMBERSHIP_EMAIL_INVALID_RESPONSE"); }
        }
    }
    public void Dispose() => client.Dispose();
}
