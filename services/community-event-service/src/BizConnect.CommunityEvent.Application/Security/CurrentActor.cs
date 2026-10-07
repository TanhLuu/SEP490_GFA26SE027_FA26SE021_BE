using System.Security.Claims;

namespace BizConnect.CommunityEvent.Application.Security;

public interface ICurrentActor
{
    bool IsAuthenticated { get; }
    Guid? AccountId { get; }
    string? Role { get; }
    IReadOnlySet<string> Permissions { get; }
    Guid? TenantId { get; }
    Guid? UnitId { get; }
    Guid? CompanyId { get; }
    string? Scope { get; }
}

// Claims are request-local authority projected from live IAM after pinned RS256 validation.
public sealed class ClaimsCurrentActor(ClaimsPrincipal principal) : ICurrentActor
{
    public bool IsAuthenticated => principal.Identity?.IsAuthenticated == true;
    private string? Single(string type)
    {
        if (!IsAuthenticated) return null;
        var values = principal.FindAll(type).Select(c => c.Value).ToArray();
        return values.Length == 1 ? values[0] : null;
    }
    private Guid? Id(string type) => Guid.TryParse(Single(type), out var id) && id != Guid.Empty ? id : null;
    public Guid? AccountId => Id("sub");
    public string? Role => Single("role");
    public Guid? TenantId => Id("tenant_id");
    public Guid? UnitId => Id("unit_id");
    public Guid? CompanyId => Id("company_id");
    public string? Scope => Single("scope_type");
    public IReadOnlySet<string> Permissions => IsAuthenticated
        ? principal.FindAll("permission").Select(c => c.Value).ToHashSet(StringComparer.Ordinal)
        : new HashSet<string>();
}
