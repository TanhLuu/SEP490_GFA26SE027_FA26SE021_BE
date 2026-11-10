using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.GetBusinessNeed;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Queries.SearchBusinessNeeds;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Queries;

public sealed class BusinessNeedQueryTests
{
    private readonly Guid _company = Guid.NewGuid();
    private readonly Guid _tenant = Guid.NewGuid();

    [Fact, UnitCase("FN-034-01", "UTCID01", "N", Pre = "Active company owner; store returns one discoverable post", Input = "Search the association", Return = "The store post")]
    public async Task FN034_01_UTCID01_SearchReturnsTheStorePost()
    {
        var post = new BusinessNeedView(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Trade need", "Details", "SELL", "ACTIVE", TestData.T0, TestData.T0, 1, [_tenant]);
        var store = new NeedStore { Discoverable = post };

        var result = await new SearchBusinessNeedsQueryHandler(TestActor.Owner(_company), store)
            .Handle(new SearchBusinessNeedsQuery(_tenant), default);

        Assert.Same(post, Assert.Single(result.Items));
    }

    [Fact, UnitCase("FN-034-01", "UTCID02", "A", Pre = "Active company owner; paused post absent from discoverable store", Input = "Open post in association", Return = "404 BUSINESS_NEED_NOT_FOUND", Exception = "RequestFailure")]
    public async Task FN034_01_UTCID02_AbsentDiscoverablePostIsNotFound()
    {
        var handler = new GetBusinessNeedQueryHandler(TestActor.Owner(_company), new NeedStore());

        var error = await Expect.Failure(() => handler.Handle(new GetBusinessNeedQuery(Guid.NewGuid(), TenantId: _tenant), default), "BUSINESS_NEED_NOT_FOUND");

        Assert.Equal(404, error.Status);
    }

    [Fact, UnitCase("FN-034-01", "UTCID03", "A", Pre = "Company owner", Input = "Search with empty tenant ID", Return = "400 INVALID_TENANT", Exception = "RequestFailure")]
    public async Task FN034_01_UTCID03_SearchRequiresTenant()
    {
        var handler = new SearchBusinessNeedsQueryHandler(TestActor.Owner(_company), new NeedStore());

        var error = await Expect.Failure(() => handler.Handle(new SearchBusinessNeedsQuery(Guid.Empty), default), "INVALID_TENANT");

        Assert.Equal(400, error.Status);
    }

    [Fact, UnitCase("FN-034-02", "UTCID02", "A", Pre = "Caller company suspended", Input = "Open post in association", Return = "403 ACTIVE_COMPANY_PROJECTION_REQUIRED", Exception = "RequestFailure")]
    public async Task FN034_02_UTCID02_CompanyMustBeActive()
    {
        var handler = new GetBusinessNeedQueryHandler(TestActor.Owner(_company), new NeedStore { CompanyActive = false });

        var error = await Expect.Failure(() => handler.Handle(new GetBusinessNeedQuery(Guid.NewGuid(), TenantId: _tenant), default), "ACTIVE_COMPANY_PROJECTION_REQUIRED");

        Assert.Equal(403, error.Status);
    }

    [Fact, UnitCase("FN-034-02", "UTCID03", "A", Pre = "Caller has no company scope", Input = "Open post in association", Return = "400 INVALID_COMPANY", Exception = "RequestFailure")]
    public async Task FN034_02_UTCID03_CompanyScopeIsRequired()
    {
        var handler = new GetBusinessNeedQueryHandler(new TestActor(), new NeedStore());

        var error = await Expect.Failure(() => handler.Handle(new GetBusinessNeedQuery(Guid.NewGuid(), TenantId: _tenant), default), "INVALID_COMPANY");

        Assert.Equal(400, error.Status);
    }
}
