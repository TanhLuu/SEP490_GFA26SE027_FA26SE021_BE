using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetTenantSupportRequest;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetTenantSupportRequest;

public sealed class GetTenantSupportRequestQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsTenantSupportRequest()
    {
        var req = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(req);

        var handler = new GetTenantSupportRequestQueryHandler(_w.Actions());
        var res = await handler.Handle(new(TestData.TenantId, req.SupportRequestId), default);

        Assert.NotNull(res);
        Assert.Equal(req.SupportRequestId, res.SupportRequestId);
    }

    [Fact]
    public async Task NonExistentRequestThrowsNotFound()
    {
        var handler = new GetTenantSupportRequestQueryHandler(_w.Actions());
        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(new(TestData.TenantId, Guid.NewGuid()), default));
    }
}
