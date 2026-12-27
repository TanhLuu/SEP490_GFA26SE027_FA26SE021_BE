using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using BizConnect.Notification.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;

namespace BizConnect.Notification.API.Security;

/// <summary>Authority is resolved from live IAM state on every operation, never from JWT role claims or request headers.</summary>
public sealed class IamNotificationIdentity(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
    : ITrustedNotificationIdentity
{
    public const string NotificationsHubPath = "/hubs/notifications";

    public async Task<ClaimsPrincipal?> Verify(HttpRequest request, CancellationToken ct)
    {
        // Internal producer authentication is independent: never forward a service credential/user token on this route to IAM.
        if (request.HttpContext.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>()
            .Any(rule => rule.Policy == InternalDeliveryAuthentication.Policy || rule.Policy == CompanyDeliveryAuthentication.Policy
                || rule.Policy == InAppProducerAuthorization.Policy) == true) return null;
        var header = request.Headers.Authorization;
        // Browser WebSockets cannot send headers: the notifications hub alone accepts the SignalR access_token query.
        if (header.Count == 0 && request.Path.StartsWithSegments(NotificationsHubPath) &&
            request.Query.TryGetValue("access_token", out var queryToken) && queryToken.Count == 1)
            header = "Bearer " + queryToken[0];
        if (header.Count != 1 || header[0] is not { Length: > 7 and <= 8192 } value ||
            !AuthenticationHeaderValue.TryParse(value, out var bearer) || !bearer.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrWhiteSpace(bearer.Parameter) || bearer.Parameter.Any(char.IsWhiteSpace)) return null;
        var configured = configuration["IamIdentity:BaseUrl"];
        if (string.IsNullOrWhiteSpace(configured)) return null;
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var baseUri) || !string.IsNullOrEmpty(baseUri.UserInfo) ||
            !string.IsNullOrEmpty(baseUri.Query) || !string.IsNullOrEmpty(baseUri.Fragment) ||
            baseUri.Scheme != Uri.UriSchemeHttps && !(environment.IsDevelopment() && baseUri.Scheme == Uri.UriSchemeHttp))
            throw new AdminFault(503, "IAM_IDENTITY_UNAVAILABLE");
        baseUri = new Uri(baseUri.AbsoluteUri.TrimEnd('/') + "/");
        try
        {
            using var profile = await Lookup(baseUri, "api/accounts/me", bearer, ct);
            if (profile is null) return null;
            var account = profile.RootElement;
            if (!account.TryGetProperty("accountId", out var id) || !id.TryGetGuid(out var accountId) || accountId == Guid.Empty ||
                !account.TryGetProperty("status", out var status) || status.GetString() != "ACTIVE") return null;
            if (request.Path.StartsWithSegments("/api/notifications/me/push-devices") ||
                request.Path == "/api/notifications/me/push-configuration")
            {
                using var company = await Lookup(baseUri, "api/accounts/me/company-access", bearer, ct);
                if (company is null) return null;
                var access = company.RootElement;
                if (access.GetProperty("scopeType").GetString() != "COMPANY" ||
                    !access.GetProperty("scopeId").TryGetGuid(out var companyId) || companyId == Guid.Empty ||
                    !access.GetProperty("roles").EnumerateArray().Any(r => r.GetProperty("code").GetString() == "BUSINESS_OWNER" && r.GetProperty("type").GetString() == "SYSTEM"))
                    return new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, accountId.ToString())], NotificationAuthentication.SchemeName));
                var owner = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, accountId.ToString()), new Claim("mobileBusiness", "true")], NotificationAuthentication.SchemeName);
                // IAM has just accepted this very token, so its session id is read without validating it again.
                if (new JsonWebTokenHandler().CanReadToken(bearer.Parameter) &&
                    new JsonWebToken(bearer.Parameter).TryGetPayloadValue<string>("sid", out var session)) owner.AddClaim(new("sid", session));
                return new ClaimsPrincipal(owner);
            }
            using var effective = await Lookup(baseUri, "api/accounts/me/permissions?scopeType=PLATFORM", bearer, ct);
            if (effective is null) return null;
            var authority = effective.RootElement;
            if (authority.GetProperty("scopeType").GetString() != "PLATFORM" ||
                authority.GetProperty("scopeId").ValueKind != JsonValueKind.Null ||
                authority.GetProperty("roles").ValueKind != JsonValueKind.Array) throw new JsonException();
            var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, accountId.ToString()) };
            if (authority.GetProperty("roles").EnumerateArray().Any(role =>
                role.GetProperty("code").GetString() == "SUPER_ADMIN" && role.GetProperty("type").GetString() == "SYSTEM"))
                claims.AddRange([new("role", "SUPER_ADMIN"), new("roleType", "SYSTEM"), new("scopeType", "PLATFORM")]);
            return new ClaimsPrincipal(new ClaimsIdentity(claims, NotificationAuthentication.SchemeName));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception error) when (error is HttpRequestException or OperationCanceledException or JsonException or
            InvalidOperationException or KeyNotFoundException)
        {
            // Never include upstream response text, access token or exception details in logs/ProblemDetails.
            throw new AdminFault(503, "IAM_IDENTITY_UNAVAILABLE");
        }
    }
    private async Task<JsonDocument?> Lookup(Uri baseUri, string path, AuthenticationHeaderValue bearer, CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, new Uri(baseUri, path));
        message.Headers.Authorization = bearer;
        using var response = await client.SendAsync(message, ct);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NoContent) return null;
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("IAM identity lookup failed.");
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
    }
}
