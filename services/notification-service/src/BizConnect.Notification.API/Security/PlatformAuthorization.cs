using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace BizConnect.Notification.API.Security;

/// <summary>The trusted adapter must verify identity/authority before producing a principal.
/// Requests, unsigned headers and frontend role strings are never authority in normal runtime.</summary>
public interface ITrustedNotificationIdentity
{
    Task<ClaimsPrincipal?> Verify(HttpRequest request, CancellationToken ct);
}
public sealed class UnavailableNotificationIdentity : ITrustedNotificationIdentity
{
    public Task<ClaimsPrincipal?> Verify(HttpRequest request, CancellationToken ct) => Task.FromResult<ClaimsPrincipal?>(null);
}
public sealed class NotificationAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, ITrustedNotificationIdentity authority)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "NotificationTrustedIdentity";
    public const string AdminPolicy = "PlatformSuperAdmin";
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var identity = await authority.Verify(Request, Context.RequestAborted);
        if (identity?.Identity?.IsAuthenticated != true) return AuthenticateResult.NoResult();
        return AuthenticateResult.Success(new AuthenticationTicket(identity, SchemeName));
    }
    public static bool IsPlatformAdmin(ClaimsPrincipal principal) => principal.Identity?.IsAuthenticated == true &&
        principal.FindFirst("role")?.Value == "SUPER_ADMIN" && principal.FindFirst("roleType")?.Value == "SYSTEM" &&
        principal.FindFirst("scopeType")?.Value == "PLATFORM" &&
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && id != Guid.Empty;
}
