using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BizConnect.Notification.API.Security;

/// <summary>Externally provisioned Community keys authenticate in-app notification production (same model as Company).</summary>
public sealed class CommunityDeliveryAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IConfiguration configuration, IWebHostEnvironment environment)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "CommunityInternalNotification";
    public const string KeyHeader = "X-Community-Delivery-KeyId";
    public const string CredentialHeader = "X-Community-Delivery-Credential";
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps && !environment.IsDevelopment()) return Denied();
        var keys = Request.Headers[KeyHeader]; var credentials = Request.Headers[CredentialHeader];
        if (keys.Count != 1 || credentials.Count != 1 || keys[0] is not { Length: > 0 and <= 50 } key ||
            !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') ||
            credentials[0] is not { Length: >= 32 and <= 512 } supplied || supplied.Any(char.IsWhiteSpace)) return Denied();
        var expected = configuration["CommunityInternalNotification:Credentials:" + key];
        if (expected is not { Length: >= 32 and <= 512 } || expected.Any(char.IsWhiteSpace)) return Denied();
        var actualBytes = Encoding.UTF8.GetBytes(supplied); var expectedBytes = Encoding.UTF8.GetBytes(expected);
        bool matches;
        try { matches = CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes); }
        finally { CryptographicOperations.ZeroMemory(actualBytes); CryptographicOperations.ZeroMemory(expectedBytes); }
        if (!matches) return Denied();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new("producer", "community-event-service")], SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
    private static Task<AuthenticateResult> Denied() => Task.FromResult(AuthenticateResult.NoResult());
}

/// <summary>Each in-app notification producer authenticates through its own scheme.</summary>
public static class InAppProducerAuthorization
{
    public const string Policy = "InAppNotificationProducer";
    public const string AccountPolicy = "NotificationAccount";
    public static readonly string[] Producers = ["company-membership-service", "community-event-service", "insights-audit-service", "platform-tenant-service", "b2b-networking-service"];
}
