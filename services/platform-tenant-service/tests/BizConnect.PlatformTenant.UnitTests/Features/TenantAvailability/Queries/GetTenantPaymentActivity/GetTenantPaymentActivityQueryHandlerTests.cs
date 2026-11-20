using BizConnect.PlatformTenant.Application.Features.TenantAvailability;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetTenantPaymentActivity;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantAvailability.Queries.GetTenantPaymentActivity;

public sealed class GetTenantPaymentActivityQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();

    private Task<TenantPaymentActivityView?> Read(GetTenantPaymentActivityQuery request, CancellationToken ct = default) =>
        new GetTenantPaymentActivityQueryHandler(_store).Handle(request, ct);

    [Fact]
    public async Task ReturnsNullForNonExistentTenant()
    {
        var res = await Read(new(Guid.NewGuid()));
        Assert.Null(res);
    }

    [Fact]
    public async Task ReturnsStatusForActiveTenant()
    {
        var res = await Read(new(TestData.TenantId));
        Assert.NotNull(res);
        Assert.Equal("ACTIVE", res.Status);
    }
}
