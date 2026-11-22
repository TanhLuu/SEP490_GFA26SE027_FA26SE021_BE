using BizConnect.IAM.Application.Features.Insights;
using BizConnect.IAM.Application.Features.Insights.Queries.GetTenantAdministrators;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Insights.Queries.GetTenantAdministrators;

public sealed class GetTenantAdministratorsQueryHandlerTests
{
    private sealed class Administrators(params Guid[] accounts) : ITenantAdministratorReader
    {
        public Task<TenantAdministrators> ReadAsync(Guid tenant, CancellationToken ct) => Task.FromResult(new TenantAdministrators(tenant, accounts));
    }

    [Fact]
    public async Task ReturnsAdministratorsOfTenant()
    {
        var tenant = Guid.NewGuid();
        var admin = Guid.NewGuid();

        var result = await new GetTenantAdministratorsQueryHandler(new Administrators(admin)).Handle(new(tenant), default);

        Assert.Equal(tenant, result.TenantId);
        Assert.Equal([admin], result.AccountIds);
    }
}
