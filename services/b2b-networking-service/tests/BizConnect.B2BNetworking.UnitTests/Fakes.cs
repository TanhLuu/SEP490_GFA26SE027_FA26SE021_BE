using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using System.Reflection;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.Meetings;

namespace BizConnect.B2BNetworking.UnitTests;

public static class Time
{
    public static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
}

public sealed class FixedClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = Time.T0;
}

public sealed class TestActor : ICurrentActor
{
    public Guid? AccountId { get; set; } = Guid.NewGuid();
    public string? Role { get; set; } = "BUSINESS_OWNER";
    public string? ScopeType { get; set; } = "COMPANY";
    public Guid? CompanyId { get; set; }
    public Guid? TenantId { get; set; }
    public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();
    public bool IsSuperAdmin => Role == "SUPER_ADMIN";
    public static TestActor Owner(Guid company) => new() { CompanyId = company };
    public static TestActor SuperAdmin() => new() { Role = "SUPER_ADMIN", ScopeType = "PLATFORM" };
}

/// <summary>Implements any interface with per-method lambdas; unconfigured members throw so a test never relies on them silently.</summary>
public class Stub<T> : DispatchProxy where T : class
{
    private readonly Dictionary<string, Func<object?[], object?>> _methods = new();
    public static (T Instance, Stub<T> Setup) Create()
    {
        var instance = Create<T, Stub<T>>();
        return (instance, (Stub<T>)(object)instance);
    }
    public Stub<T> On(string method, Func<object?[], object?> body) { _methods[method] = body; return this; }
    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        => _methods.TryGetValue(targetMethod!.Name, out var body) ? body(args ?? [])
            : throw new NotSupportedException($"{typeof(T).Name}.{targetMethod.Name} is not configured in this test.");
}

public sealed class Directory(bool member = true) : ICompanyDirectoryStore
{
    public readonly List<CompanyView> Companies = new();
    public Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken cancellationToken) => Task.FromResult(member);
    public Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access, CancellationToken cancellationToken)
    {
        var rows = Companies.Where(c => c.CompanyId != access.CompanyId && (query.Keyword is null || c.DisplayName.Contains(query.Keyword, StringComparison.OrdinalIgnoreCase))
            && (query.IndustryId is null || c.Industries.Any(i => i.IndustryId == query.IndustryId))).ToList();
        return Task.FromResult(new PagedResult<CompanyView>(rows.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList(), query.Page, query.PageSize, rows.Count));
    }
    public Task<CompanyView?> GetAsync(Guid companyId, DirectoryAccess access, CancellationToken cancellationToken)
        => Task.FromResult(Companies.FirstOrDefault(c => c.CompanyId == companyId));
}

public sealed class Authority(bool active = true) : ICompanyAuthority
{
    public Task<bool> RefreshAsync(Guid company, CancellationToken ct) => Task.FromResult(active);
    public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
}

public sealed class CardProfiles : IBusinessCardProfiles
{
    public Task<BusinessCardDetails> ReadAsync(Guid company, bool own, CancellationToken ct)
        => Task.FromResult(new BusinessCardDetails(company, "ABC Corp", null, own ? "Cong ty TNHH ABC" : null, own ? "0123456789" : null,
            "Phan phoi thiet bi", "lienhe@abc.vn", own ? "0901234567" : null, null, null, true, []));
}

public sealed class OwnerName : IBusinessCardOwnerProfile
{
    public Task<string> NameAsync(Guid accountId, CancellationToken ct) => Task.FromResult("Pham Van D");
}

public sealed class Representation(bool represents = true) : IMeetingParticipantVerifier
{
    public Task<bool> RepresentsAsync(Guid account, Guid company, CancellationToken ct) => Task.FromResult(represents);
}

public sealed class PackageAccess(bool enabled = true) : IB2BPackageAccess
{
    public Task RequireAsync(object request, CancellationToken ct) => Task.CompletedTask;
    public Task RequireCompanyAsync(Guid company, CancellationToken ct) => enabled ? Task.CompletedTask : throw new RequestFailure(403, "B2B_PACKAGE_REQUIRED");
    public Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Task.CompletedTask;
    public Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct) => Task.FromResult(enabled);
}
