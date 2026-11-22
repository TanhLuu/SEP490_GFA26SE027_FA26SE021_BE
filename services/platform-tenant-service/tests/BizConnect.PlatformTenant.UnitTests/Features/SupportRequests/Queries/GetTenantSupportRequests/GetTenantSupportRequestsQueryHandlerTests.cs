using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetTenantSupportRequests;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetTenantSupportRequests;

public sealed class GetTenantSupportRequestsQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsPagedRequests()
    {
        var handler = new GetTenantSupportRequestsQueryHandler(_w.Store.Lists);
        var res = await handler.Handle(new(null, 1, 10), default);

        Assert.NotNull(res);
    }
}
