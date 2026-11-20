using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Industries.Queries.IndustryList;
using BizConnect.CompanyMembership.Application.Features.Industries;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Queries.IndustryList;

public sealed class IndustryListQueryHandlerTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();

    private Task<MembershipPage<IndustryCatalogView>> Read(IndustryListQuery request, CancellationToken ct = default) =>
        new IndustryListQueryHandler(_actor, _store).Handle(request, ct);

    [Fact]
    public async Task InvalidPageIsRejectedBeforeRead()
    {
        await Expect.Failure(() => Read(new(null, null, 1, 101)), "INVALID_PAGINATION", status: 400);
        Assert.Equal(0, _store.Reads);
    }
}
