using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability.Queries.GetTenantPaymentActivity;
using BizConnect.PlatformTenant.Application.Features.TenantAvailability;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantAvailability.Queries;

// FN-013-01 Look up associations and operational status
public sealed class GetTenantPaymentActivityTests
{
    private readonly FakeTenantStore _store = new();

    private Task<TenantPaymentActivityView?> Read(GetTenantPaymentActivityQuery request, CancellationToken ct = default) =>
        new GetTenantPaymentActivityQueryHandler(_store).Handle(request, ct);

    [Fact, UnitCase("FN-013-01", "UTCID05", "N", Pre = "Valid stored state", Input = "Tenant resource id",
        Return = "Current tenant status/version", Exception = "None")]
    public async Task FN013_01_UTCID05_ReturnsCurrentPaymentResourceState()
    {
        var result = await Read(new(TestData.TenantId));

        Assert.Equal((TestData.TenantId, "ACTIVE", _store.Row!.Version), (result!.ResourceId, result.Status, result.Version));
    }
}
