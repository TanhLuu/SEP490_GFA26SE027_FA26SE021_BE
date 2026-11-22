using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetAdminSupportRequests;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetAdminSupportRequests;

public sealed class GetAdminSupportRequestsQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsPagedRequestsForAdmin()
    {
        var handler = new GetAdminSupportRequestsQueryHandler(_w.Store.Lists);
        var res = await handler.Handle(new(null, 1, 10), default);

        Assert.NotNull(res);
    }
}
