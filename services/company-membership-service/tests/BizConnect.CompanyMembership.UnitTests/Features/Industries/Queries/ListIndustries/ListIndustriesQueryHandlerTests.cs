using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.ListIndustries;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Queries.ListIndustries;

public sealed class ListIndustriesQueryHandlerTests
{
    private readonly CompaniesWorld _world = new();

    private Task<IReadOnlyList<IndustryCatalogView>> Handle(string? search = null, int page = 1, int size = 20) =>
        new ListIndustriesQueryHandler(_world.Actor, new FakeCompanyDirectory(_world.Store)).Handle(new(search, page, size), default);

    [Fact]
    public async Task ReturnsIndustries()
    {
        _world.Store.Seed(new Industry { IndustryId = Guid.NewGuid(), Code = "IT", Name = "Information Technology", Status = ActiveStatus.ACTIVE });

        var result = await Handle();

        Assert.NotEmpty(result);
    }

    [Fact]
    public async Task InvalidPageThrows()
    {
        await Expect.Failure(() => Handle(page: 0), "INVALID_PAGINATION");
    }
}
