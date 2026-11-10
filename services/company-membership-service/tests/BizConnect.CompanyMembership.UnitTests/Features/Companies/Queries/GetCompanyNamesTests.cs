using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries;

public sealed class GetCompanyNamesTests
{
    private readonly CompaniesWorld _world = new();

    [Fact]
    public async Task Returns_only_requested_verified_names_without_writes()
    {
        var verified = TestData.Company();
        var fallback = TestData.Company();
        fallback.CompanyId = Guid.NewGuid();
        fallback.DisplayName = "";
        var unverified = TestData.Company();
        unverified.CompanyId = Guid.NewGuid();
        unverified.VerifiedAt = null;
        var other = TestData.Company();
        other.CompanyId = Guid.NewGuid();
        foreach (var company in new[] { verified, fallback, unverified, other })
            _world.Store.Seed(company);

        var result = await Handler().Handle(new([verified.CompanyId, fallback.CompanyId, verified.CompanyId, unverified.CompanyId, Guid.NewGuid()]), default);

        Assert.Equal(new[] { new CompanyName(verified.CompanyId, verified.DisplayName), new CompanyName(fallback.CompanyId, fallback.LegalName) }, result);
        Assert.Contains("SUPER_ADMIN_REQUIRED", _world.Actor.Checks);
        Assert.Equal(0, _world.Store.Saves);
    }

    [Fact]
    public async Task Rejects_non_super_admin_before_returning_names()
    {
        _world.Actor.SuperAdmin = false;
        _world.Store.Seed(TestData.Company());

        await Expect.Failure(() => Handler().Handle(new([TestData.CompanyId]), default), "SUPER_ADMIN_REQUIRED", status: 403);
    }

    public static IEnumerable<object?[]> InvalidIds()
    {
        yield return [null];
        yield return [Array.Empty<Guid>()];
        yield return [new[] { Guid.Empty }];
        yield return [Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray()];
    }

    [Theory, MemberData(nameof(InvalidIds))]
    public async Task Rejects_invalid_or_unbounded_requests(Guid[]? ids)
    {
        await Expect.Failure(() => Handler().Handle(new(ids), default), "INVALID_COMPANY_IDS", status: 400);
        Assert.Equal(0, _world.Store.Saves);
    }

    private GetCompanyNamesQueryHandler Handler() => new(_world.Actor, new FakeCompanyDirectory(_world.Store));
}
