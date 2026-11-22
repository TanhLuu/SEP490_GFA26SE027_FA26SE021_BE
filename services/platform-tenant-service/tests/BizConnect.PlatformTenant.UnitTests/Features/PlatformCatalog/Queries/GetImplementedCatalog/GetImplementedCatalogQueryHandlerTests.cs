using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetImplementedCatalog;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetImplementedCatalog;

public sealed class GetImplementedCatalogQueryHandlerTests
{
    [Fact]
    public async Task ReturnsImplementedCatalogDefinition()
    {
        var res = await new GetImplementedCatalogQueryHandler().Handle(new(), default);
        Assert.NotNull(res);
        Assert.NotEmpty(res.Features);
        Assert.NotEmpty(res.Quotas);
    }
}
