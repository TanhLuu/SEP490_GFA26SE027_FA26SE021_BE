using BizConnect.Tenancy;
using Microsoft.AspNetCore.Authentication;

namespace BizConnect.Notification.API.Security;

/// <summary>
/// Platform &amp; Tenant's in-app notices: a short-lived machine token signed with the platform key that this service
/// already trusts for association storage (<c>PlatformServiceAuthentication:Issuer|KeyId|PublicKeyPem</c>), with its own
/// scope, instead of a shared secret that never expires. A notice for one association carries that association in the
/// token (<c>platform.tenant</c>); a notice for platform administrators carries none.
/// </summary>
public static class PlatformDeliveryAuthentication
{
    public const string SchemeName = "PlatformInternalNotification";
    public const string Scope = "notification.in-app.deliver";
    public const string Producer = "platform-tenant-service";

    public static AuthenticationBuilder AddPlatformDeliveryAuthentication(this IServiceCollection services) =>
        services.AddPlatformServiceAuthentication(SchemeName, "notification-service", Scope, options =>
        {
            options.RequireTenant = false;
            options.Claims.Add(new("producer", Producer));
        });

    /// <summary>A platform notice may only address the association its token is bound to, or no association at all.</summary>
    public static bool Allows(System.Security.Claims.ClaimsPrincipal caller, Guid? tenantId) =>
        caller.FindFirst("producer")?.Value != Producer || caller.FindFirst("platform.tenant")?.Value == tenantId?.ToString("D");
}
