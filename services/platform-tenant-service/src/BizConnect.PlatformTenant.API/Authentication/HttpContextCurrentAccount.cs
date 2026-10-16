using BizConnect.PlatformTenant.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace BizConnect.PlatformTenant.API.Authentication;

public sealed class HttpContextCurrentAccount(
    IHttpContextAccessor httpContextAccessor,
    IOptions<JwtOptions> jwtOptions) : ICurrentAccount
{
    private readonly JwtOptions _jwtOptions = jwtOptions.Value;

    private System.Security.Claims.ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public string? IpAddress
    {
        get
        {
            var address = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress;
            return address?.IsIPv4MappedToIPv6 == true ? address.MapToIPv4().ToString() : address?.ToString();
        }
    }

    public Guid? AccountId => IsAuthenticated
        ? ReadGuidClaim(_jwtOptions.AccountIdClaim)
        : null;

    public Guid? TenantId => IsAuthenticated
        ? ReadGuidClaim(_jwtOptions.TenantIdClaim)
        : null;

    public Guid? CompanyId => IsAuthenticated
        ? ReadGuidClaim(_jwtOptions.CompanyIdClaim)
        : null;

    public IReadOnlyCollection<string> Roles => ReadClaims(_jwtOptions.RoleClaim);

    public IReadOnlyCollection<string> Permissions => ReadClaims(_jwtOptions.PermissionClaim);

    public bool IsSuperAdmin => Roles.Contains(
        _jwtOptions.SuperAdminRole,
        StringComparer.OrdinalIgnoreCase);

    public bool HasPermission(string permission) =>
        !string.IsNullOrWhiteSpace(permission)
        && Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);

    private Guid? ReadGuidClaim(string claimType)
    {
        var value = Principal?.FindFirst(claimType)?.Value;
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private IReadOnlyCollection<string> ReadClaims(string claimType)
    {
        if (!IsAuthenticated)
        {
            return Array.Empty<string>();
        }

        return Principal!
            .FindAll(claimType)
            .Select(claim => claim.Value)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
