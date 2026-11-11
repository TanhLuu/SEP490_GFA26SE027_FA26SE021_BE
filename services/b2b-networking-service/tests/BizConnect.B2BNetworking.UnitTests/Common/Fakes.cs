using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Common;

public static class TestData
{
    public static readonly Guid ProductCategoryId = Guid.Parse("2a82502d-bd6a-58ff-9087-171b995522ef");
    public static readonly Guid ProductCategoryParentId = Guid.Parse("23dc75aa-2e0c-5773-8a5e-266f9416ed75");
    public static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
}

public sealed class FixedClock : IClock
{
    public DateTimeOffset UtcNow { get; set; } = TestData.T0;
}

/// <summary>The signed-in caller; a business owner unless told otherwise.</summary>
public sealed class TestActor : ICurrentActor
{
    public Guid? AccountId { get; set; } = Guid.NewGuid();
    public string? Role { get; set; } = "BUSINESS_OWNER";
    public string? ScopeType { get; set; } = "COMPANY";
    public Guid? CompanyId { get; set; }
    public Guid? TenantId { get; set; }
    public IReadOnlySet<string> Permissions { get; set; } = new HashSet<string>();

    public static TestActor Owner(Guid company) => new() { CompanyId = company };
    public static TestActor SuperAdmin() => new() { Role = "SUPER_ADMIN", ScopeType = "PLATFORM" };
}

public static class Expect
{
    public static async Task<RequestFailure> Failure(Func<Task> action, string code)
    {
        var error = await Assert.ThrowsAsync<RequestFailure>(action);
        Assert.Equal(code, error.Code);
        return error;
    }
}

/// <summary>Association member directory; the caller can be told it is not an eligible member.</summary>
public sealed class DirectoryStore(bool member = true) : ICompanyDirectoryStore
{
    public readonly List<CompanyView> Companies = new();

    public Task<bool> HasEligibleMembershipAsync(Guid tenantId, Guid companyId, CancellationToken ct) => Task.FromResult(member);
    public Task<PagedResult<CompanyView>> SearchAsync(SearchCompaniesQuery query, DirectoryAccess access, CancellationToken ct)
    {
        var rows = Companies.Where(c => c.CompanyId != access.CompanyId
            && (query.Keyword is null || c.DisplayName.Contains(query.Keyword, StringComparison.OrdinalIgnoreCase))).ToList();
        return Task.FromResult(new PagedResult<CompanyView>(rows, query.Page, query.PageSize, rows.Count));
    }
    public Task<CompanyView?> GetAsync(Guid companyId, DirectoryAccess access, CancellationToken ct) => Task.FromResult(Companies.FirstOrDefault(c => c.CompanyId == companyId));
}

/// <summary>Live company status; records which companies were refreshed.</summary>
public sealed class Authority(bool active = true) : ICompanyAuthority
{
    public readonly List<Guid> Refreshed = new();
    public Task<bool> RefreshAsync(Guid company, CancellationToken ct) { Refreshed.Add(company); return Task.FromResult(active); }
    public Task RefreshDirectoryAsync(CancellationToken ct) => Task.CompletedTask;
}

/// <summary>B2B package of the association; can be switched off.</summary>
public sealed class PackageAccess(bool enabled = true) : IB2BPackageAccess
{
    public int Checks { get; private set; }
    public Task RequireAsync(object request, CancellationToken ct) { Checks++; return enabled ? Task.CompletedTask : throw new RequestFailure(403, "B2B_PACKAGE_REQUIRED"); }
    public Task RequireCompanyAsync(Guid company, CancellationToken ct) => enabled ? Task.CompletedTask : throw new RequestFailure(403, "B2B_PACKAGE_REQUIRED");
    public Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Task.CompletedTask;
    public Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct) => Task.FromResult(enabled);
}

/// <summary>Company card data; private fields only for the company's own card.</summary>
public sealed class CardProfiles : IBusinessCardProfiles
{
    public Task<BusinessCardDetails> ReadAsync(Guid company, bool own, CancellationToken ct) =>
        Task.FromResult(new BusinessCardDetails(company, "ABC Corp", null, own ? "Công ty TNHH ABC" : null, own ? "0123456789" : null,
            "Phân phối thiết bị", "lienhe@abc.vn", own ? "0901234567" : null, null, null, true, []));
}

public sealed class OwnerName : IBusinessCardOwnerProfile
{
    public Task<string> NameAsync(Guid accountId, CancellationToken ct) => Task.FromResult("Phạm Văn D");
}

public sealed class Representation(bool represents = true) : IMeetingParticipantVerifier
{
    public Task<bool> RepresentsAsync(Guid account, Guid company, CancellationToken ct) => Task.FromResult(represents);
}


/// <summary>Measurement unit catalog with "Tấn" and "Kg"; records the active filter it was asked for.</summary>
public sealed class UnitStore : IMeasurementUnitStore
{
    public readonly List<MeasurementUnit> Units = [MeasurementUnitRules.Create("Tấn", true, TestData.T0), MeasurementUnitRules.Create("Kg", true, TestData.T0)];
    public bool? LastActiveFilter;
    public Guid? Deleted;

    public Task<PagedResult<MeasurementUnit>> ListAsync(string? search, bool? active, int page, int pageSize, CancellationToken ct)
    {
        LastActiveFilter = active;
        return Task.FromResult(new PagedResult<MeasurementUnit>(Units, page, pageSize, Units.Count));
    }
    public Task<MeasurementUnit> SaveAsync(Guid? id, MeasurementUnitInput input, DateTimeOffset now, CancellationToken ct)
    {
        var unit = MeasurementUnitRules.Create(input.Name, input.IsActive, now, input.BaseUnitId, input.FactorToBase);
        Units.Add(unit);
        return Task.FromResult(unit);
    }
    public Task DeleteAsync(Guid id, long version, CancellationToken ct) { Deleted = id; return Task.CompletedTask; }
    public Task<IReadOnlySet<Guid>> BaseUnitIdsAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlySet<Guid>>(Units.Where(x => x.BaseUnitId.HasValue).Select(x => x.BaseUnitId!.Value).ToHashSet());
}
