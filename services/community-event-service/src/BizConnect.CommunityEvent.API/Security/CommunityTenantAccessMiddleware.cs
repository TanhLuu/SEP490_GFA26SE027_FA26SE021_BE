using BizConnect.CommunityEvent.Application.Common;

namespace BizConnect.CommunityEvent.API.Security;

/// <summary>Consumer content needs an active association; its staff retain historical reads, and its admin the few
/// changes marked <see cref="AllowWhileSuspendedAttribute"/>. A member keeps reading its own registrations
/// (<see cref="AllowOwnRegistrationReadAttribute"/>).</summary>
public sealed class CommunityTenantAccessMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, ICurrentActor actor, ICommunityPackagePolicy policy, InactiveAssociationAccess access)
    {
        var path = context.Request.Path;
        if (HttpMethods.IsOptions(context.Request.Method)
            || !Guid.TryParse(context.GetRouteValue("tenantId")?.ToString(), out var tenant)
            || tenant == Guid.Empty
            || !(path.StartsWithSegments("/api/tenants") || path.StartsWithSegments("/api/public/tenants")))
        {
            await next(context);
            return;
        }

        var publicContent = path.StartsWithSegments("/api/public/tenants");
        var management = actor.IsAuthenticated && actor.TenantId == tenant
            && actor.Role is "ASSOCIATION_ADMIN" or "CUSTOM";
        var read = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
        if (publicContent || actor.IsAuthenticated && actor.Role == "BUSINESS_OWNER")
        {
            context.Response.Headers.CacheControl = "no-store";
            var status = await policy.TenantStatusAsync(tenant, context.RequestAborted);
            if (status != "ACTIVE")
            {
                if (publicContent || !read || status is not ("SUSPENDED" or "CLOSING" or "CLOSED")
                    || context.GetEndpoint()?.Metadata.GetMetadata<AllowOwnRegistrationReadAttribute>() is null)
                    throw new ForbiddenException("TENANT_NOT_ACTIVE");
                access.LimitToOwnRegistration();
            }
        }
        else if (management && !read)
        {
            var settling = actor.Role == "ASSOCIATION_ADMIN" && context.GetEndpoint()?.Metadata.GetMetadata<AllowWhileSuspendedAttribute>() is not null
                && await policy.TenantStatusAsync(tenant, context.RequestAborted) == "SUSPENDED";
            if (!settling)
                await policy.RequireOperationalAsync(tenant, context.RequestAborted);
        }

        await next(context);
    }
}
