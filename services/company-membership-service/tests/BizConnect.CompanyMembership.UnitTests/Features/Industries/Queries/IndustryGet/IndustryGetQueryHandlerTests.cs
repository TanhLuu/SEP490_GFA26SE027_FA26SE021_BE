using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryGet;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Queries.IndustryGet;

public sealed class IndustryGetQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private IndustryCatalogActions Actions() => new(_store,_actor,_clock,_store);

    [Fact]
    public async Task ReturnsIndustryDto()
    {
        var row = _store.Seed(TestData.Industry());

        var result = await new IndustryGetQueryHandler(Actions(), _actor).Handle(new(row.IndustryId), default);

        Assert.Equal((row.IndustryId, "IT"), (result.IndustryId, result.Code));
        Assert.Equal(0, _store.Saves);
    }
}
