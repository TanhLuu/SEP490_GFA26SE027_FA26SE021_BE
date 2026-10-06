using BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetPlans;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class MediatRSmokeTests
{
    [Fact]
    [Trait("Category", "Smoke")]
    public async Task MediatR_ResolvesAndDispatchesCatalogQuery()
    {
        await using var factory = new PlatformTenantWebApplicationFactory(useRelationalDatabase: true);
        using var scope = factory.Services.CreateScope();
        var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
        Assert.NotNull(mediator);

        var query = new GetPlansQuery(null);
        var result = await mediator.Send(query);
        Assert.NotNull(result);
    }
}
