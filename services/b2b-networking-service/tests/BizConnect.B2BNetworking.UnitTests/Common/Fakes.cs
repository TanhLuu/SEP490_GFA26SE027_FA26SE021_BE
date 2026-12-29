using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.BusinessCards;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.Meetings;
using BizConnect.B2BNetworking.Application.Features.ProductCategories;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Common;

public static class TestData
{
    public static readonly Guid ProductCategoryId = Guid.Parse("31ca89a5-0d46-5056-80ef-eb9cf734f548");
    public static readonly Guid ProductCategoryParentId = Guid.Parse("5cd02ebe-9726-5c54-ba5e-ac4dc869bbfc");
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
    public static async Task<RequestFailure> Failure(Func<Task> action, string code, int? status = null)
    {
        var error = await Assert.ThrowsAsync<RequestFailure>(action);
        Assert.Equal(code, error.Code);
        if (status is { } expected) Assert.Equal(expected, error.Status);
        return error;
    }
}

/// <summary>Live company status; records which companies and which association's directory were refreshed.</summary>
public sealed class Authority(bool active = true) : ICompanyAuthority
{
    public readonly List<Guid> Refreshed = new();
    public readonly List<Guid?> Directories = new();
    public Task<bool> RefreshAsync(Guid company, CancellationToken ct) { Refreshed.Add(company); return Task.FromResult(active); }
    public Task RefreshDirectoryAsync(Guid? tenant, CancellationToken ct) { Directories.Add(tenant); return Task.CompletedTask; }
}

/// <summary>B2B package of the association; can be switched off or fail with a specific company-check error.</summary>
public sealed class PackageAccess(bool enabled = true) : IB2BPackageAccess
{
    public int Checks { get; private set; }
    public int TenantChecks { get; private set; }
    public RequestFailure? CompanyFailure { get; set; }
    public RequestFailure? TenantFailure { get; set; }

    public Task RequireAsync(object request, CancellationToken ct) { Checks++; return enabled ? Task.CompletedTask : throw new RequestFailure(403, "B2B_PACKAGE_REQUIRED"); }
    public Task RequireCompanyAsync(Guid company, CancellationToken ct)
    {
        if (CompanyFailure is not null) throw CompanyFailure;
        return enabled ? Task.CompletedTask : throw new RequestFailure(403, "B2B_PACKAGE_REQUIRED");
    }
    public Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Task.CompletedTask;
    public Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct)
    {
        TenantChecks++;
        if (TenantFailure is not null) throw TenantFailure;
        return Task.FromResult(enabled);
    }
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
