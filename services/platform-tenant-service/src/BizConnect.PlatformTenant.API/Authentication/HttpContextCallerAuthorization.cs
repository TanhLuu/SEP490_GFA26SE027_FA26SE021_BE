using BizConnect.PlatformTenant.Application.Abstractions.Security;

namespace BizConnect.PlatformTenant.API.Authentication;

public sealed class HttpContextCallerAuthorization(IHttpContextAccessor accessor) : ICallerAuthorization
{
    public string? Header => accessor.HttpContext?.Request.Headers.Authorization.ToString();
}
