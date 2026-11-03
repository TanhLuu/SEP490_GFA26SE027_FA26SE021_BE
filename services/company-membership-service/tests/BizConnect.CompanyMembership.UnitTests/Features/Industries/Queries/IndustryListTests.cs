using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList;
using BizConnect.CompanyMembership.Application.Features.Industries;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Queries;

// FN-023-01 Look up, create and edit industries
public sealed class IndustryListTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();

    private Task<MembershipPage<IndustryCatalogView>> Read(IndustryListQuery request, CancellationToken ct = default) =>
        new IndustryListQueryHandler(_actor, _store).Handle(request, ct);

    [Fact, UnitCase("FN-023-01", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN023_01_UTCID04_FiltersAndMapsCatalogPage()
    {
        _store.Seed(TestData.Industry());
        _store.Seed(new Industry { IndustryId = Guid.NewGuid(), Code = "FOOD", Name = "Food", Status = ActiveStatus.ACTIVE });

        var result = await Read(new("techn", ActiveStatus.ACTIVE, 1, 10));

        Assert.Equal((1, "IT"), (result.Total, Assert.Single(result.Items).Code));
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-023-01", "UTCID05", "B", Pre = "Valid stored state", Input = "Page size 101",
        Return = "No store read", Exception = "BusinessException:400")]
    public async Task FN023_01_UTCID05_InvalidPageIsRejectedBeforeRead()
    {
        await Expect.Failure(() => Read(new(null, null, 1, 101)), "INVALID_PAGINATION", status: 400);
        Assert.Equal(0, _store.Reads);
    }
}
