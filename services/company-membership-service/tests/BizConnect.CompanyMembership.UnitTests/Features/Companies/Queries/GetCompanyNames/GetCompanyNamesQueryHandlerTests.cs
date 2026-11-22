using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Companies.Queries.GetCompanyNames;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Companies.Queries.GetCompanyNames;

public sealed class GetCompanyNamesQueryHandlerTests
{
    private readonly CompaniesWorld _world = new();

    private Task<IReadOnlyList<CompanyName>> Handle(IReadOnlyList<Guid> ids) =>
        new GetCompanyNamesQueryHandler(_world.Actor, new FakeCompanyDirectory(_world.Store)).Handle(new(ids), default);

    [Fact]
    public async Task ReturnsCompanyNames()
    {
        TestData.ApprovedBusiness(_world.Store);

        var result = await Handle([TestData.CompanyId]);

        Assert.Single(result);
        Assert.Equal(TestData.CompanyId, result[0].CompanyId);
    }

    [Fact]
    public async Task EmptyCompanyIdsThrows()
    {
        await Expect.Failure(() => Handle([]), "INVALID_COMPANY_IDS");
    }

    [Fact]
    public async Task MoreThan100IdsThrows()
    {
        var ids = Enumerable.Range(0, 101).Select(_ => Guid.NewGuid()).ToArray();
        await Expect.Failure(() => Handle(ids), "INVALID_COMPANY_IDS");
    }
}
