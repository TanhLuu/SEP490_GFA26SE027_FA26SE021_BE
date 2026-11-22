using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BizConnect.Notification.API.Security;

/// <summary>Only externally provisioned B2B delivery keys authenticate this purpose-specific producer boundary.</summary>
public sealed class B2BDeliveryAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IConfiguration configuration, IWebHostEnvironment environment)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "B2BInternalNotificationDelivery";
    public const string Policy = "B2BNotificationProducer";
    public const string KeyHeader = "X-B2B-Delivery-KeyId";
    public const string CredentialHeader = "X-B2B-Delivery-Credential";
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps && !environment.IsDevelopment()) return Denied();
        var keys = Request.Headers[KeyHeader]; var credentials = Request.Headers[CredentialHeader];
        if (keys.Count != 1 || credentials.Count != 1 || keys[0] is not { Length: > 0 and <= 50 } key ||
            !key.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-') ||
            credentials[0] is not { Length: >= 32 and <= 512 } supplied || supplied.Any(char.IsWhiteSpace)) return Denied();
        var expected = configuration["B2BInternalNotification:Credentials:" + key];
        if (expected is not { Length: >= 32 and <= 512 } || expected.Any(char.IsWhiteSpace)) return Denied();
        // No producer-name header grants authority. Equal-time comparison; keys rotate through external config, never DB.
        var actualBytes = Encoding.UTF8.GetBytes(supplied); var expectedBytes = Encoding.UTF8.GetBytes(expected);
        bool matches;
        try { matches = CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes); }
        finally { CryptographicOperations.ZeroMemory(actualBytes); CryptographicOperations.ZeroMemory(expectedBytes); }
        if (!matches) return Denied();
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new("producer", "b2b-networking-service")], SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }
    private static Task<AuthenticateResult> Denied() => Task.FromResult(AuthenticateResult.NoResult());
}
