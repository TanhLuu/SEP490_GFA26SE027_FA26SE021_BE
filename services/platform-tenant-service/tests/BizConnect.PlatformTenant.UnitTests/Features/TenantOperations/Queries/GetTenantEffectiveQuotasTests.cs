using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.GetTenantEffectiveQuotas;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantOperations.Queries;

// FN-017-01 View features, quotas and usage
public sealed class GetTenantEffectiveQuotasTests
{
    private readonly TenantOperationsWorld _w = new();

    [Fact, UnitCase("FN-017-01", "UTCID05", "N", Pre = "Valid stored state", Input = "GetTenantEffectiveQuotas query",
        Return = "Purchased values without overrides", Exception = "None")]
    public async Task FN017_01_UTCID05_ReturnsPurchasedEffectiveValues()
    {
        TestData.Limit(_w.Store, "ACTIVE_MEMBERS", 20);

        var result = await new GetTenantEffectiveQuotasQueryHandler(_w.Access(), _w.Clock, _w.Actions()).Handle(new(TestData.TenantId), default);

        Assert.Equal(("ACTIVE_MEMBERS", 20m), (Assert.Single(result.Quotas).Code, result.Quotas.Single().LimitValue));
        Assert.Equal(0, _w.Store.Saves);
    }
}
