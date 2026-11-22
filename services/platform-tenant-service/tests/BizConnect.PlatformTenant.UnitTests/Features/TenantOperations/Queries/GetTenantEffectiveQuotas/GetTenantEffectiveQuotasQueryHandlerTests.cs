using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveQuotas;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Queries.GetTenantEffectiveQuotas;

public sealed class GetTenantEffectiveQuotasQueryHandlerTests
{
    private readonly TenantOperationsWorld _w = new();

    [Fact]
    public async Task ReturnsEffectiveQuotasForTenant()
    {
        var handler = new GetTenantEffectiveQuotasQueryHandler(_w.Access(), _w.Clock, _w.Actions());
        var res = await handler.Handle(new(TestData.TenantId), default);
        Assert.NotNull(res);
        Assert.Equal(TestData.TenantId, res.TenantId);
    }
}
