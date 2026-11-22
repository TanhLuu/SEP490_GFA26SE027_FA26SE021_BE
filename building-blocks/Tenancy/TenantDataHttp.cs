using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace BizConnect.Tenancy;

public static class TenantDataHttp
{
    /// <summary>Scopes every request to the association named by its route (<c>{tenantId}</c>) or, for private
    /// machine reads, by the <c>tenantId</c> query parameter. Requests outside association routes stay service-wide.
    /// The scope only narrows what the database returns; authorization still decides who may call the route.
    /// Must run after routing (WebApplication routes first by default).</summary>
    /// <param name="queryScopedPrefixes">Further routes that name their association in the <c>tenantId</c> query parameter
    /// (e.g. an administrator workspace); the route's own authorization still checks the caller's role there.</param>
    public static IApplicationBuilder UseTenantDataScope(this IApplicationBuilder app, params string[] queryScopedPrefixes) => app.Use(async (context, next) =>
    {
        using var scope = TenantData.Enter(Resolve(context, queryScopedPrefixes));
        await next(context);
    });

    public static TenantDataScope Resolve(HttpContext context, params string[] queryScopedPrefixes)
    {
        var tenant = Parse(context.GetRouteValue("tenantId")?.ToString());
        if (tenant is null && (context.Request.Path.StartsWithSegments("/api/internal")
                || queryScopedPrefixes.Any(prefix => context.Request.Path.StartsWithSegments(prefix))))
            tenant = Parse(context.Request.Query["tenantId"].ToString());
        return tenant is { } id ? TenantDataScope.ForTenant(id) : TenantDataScope.SystemWide;
    }

    private static Guid? Parse(string? value) => Guid.TryParse(value, out var id) && id != Guid.Empty ? id : null;
}
