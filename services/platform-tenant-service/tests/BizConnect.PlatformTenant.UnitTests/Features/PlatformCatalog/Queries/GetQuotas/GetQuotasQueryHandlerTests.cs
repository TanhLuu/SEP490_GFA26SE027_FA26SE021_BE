using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotas;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetQuotas;

public sealed class GetQuotasQueryHandlerTests
{
    private readonly FakeCatalog _store = new();

    [Fact]
    public async Task ReturnsQuotasList()
    {
        var handler = new GetQuotasQueryHandler(_store);
        var res = await handler.Handle(new(), default);
        Assert.NotNull(res);
    }
}
