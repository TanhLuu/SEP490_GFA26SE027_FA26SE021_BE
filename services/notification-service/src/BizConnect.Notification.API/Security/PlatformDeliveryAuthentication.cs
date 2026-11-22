using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BizConnect.Notification.API.Security;

public sealed class PlatformDeliveryAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IConfiguration config, IWebHostEnvironment environment)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "PlatformInternalNotification";
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.IsHttps && !environment.IsDevelopment()) return Denied();
        var ids = Request.Headers["X-Platform-Delivery-KeyId"];
        var credentials = Request.Headers["X-Platform-Delivery-Credential"];
        if (ids.Count != 1 || credentials.Count != 1 || ids[0] is not {Length: > 0 and <= 50} id
            || !id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-')
            || credentials[0] is not {Length: >= 32 and <= 512} supplied || supplied.Any(char.IsWhiteSpace)) return Denied();
        var expected = config["PlatformInternalNotification:Credentials:" + id];
        if (expected is not {Length: >= 32 and <= 512} || expected.Any(char.IsWhiteSpace)) return Denied();
        var actualBytes = Encoding.UTF8.GetBytes(supplied); var expectedBytes = Encoding.UTF8.GetBytes(expected);
        bool match;
        try { match = CryptographicOperations.FixedTimeEquals(actualBytes,expectedBytes); }
        finally { CryptographicOperations.ZeroMemory(actualBytes); CryptographicOperations.ZeroMemory(expectedBytes); }
        if (!match) return Denied();
        var identity = new ClaimsPrincipal(new ClaimsIdentity([new Claim("producer","platform-tenant-service")],SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(identity,SchemeName)));
    }
    private static Task<AuthenticateResult> Denied() => Task.FromResult(AuthenticateResult.NoResult());
}
