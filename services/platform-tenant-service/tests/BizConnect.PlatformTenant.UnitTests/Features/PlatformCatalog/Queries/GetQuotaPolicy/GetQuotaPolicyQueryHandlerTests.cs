using BizConnect.PlatformTenant.Application.Features.PlatformCatalog.Queries.GetQuotaPolicy;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.PlatformCatalog.Queries.GetQuotaPolicy;

/// <summary>
/// Resolve the tenant quota policy and distinguish an unknown tenant.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetQuotaPolicyQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();
    private readonly TestClock _clock = new();

    [Trait("Type", "N")]
    [Fact]
    public async Task ResolvesQuotaPolicyForTenant()
    {
        var ops = new TenantOperationsActions(_store);
        var handler = new GetQuotaPolicyQueryHandler(_store, _clock, ops);
        var res = await handler.Handle(new(TestData.TenantId, "MAX_ADMIN_ACCOUNTS"), default);

        Assert.NotNull(res);
        Assert.Equal(TestData.TenantId, res.TenantId);
        Assert.Equal("MAX_ADMIN_ACCOUNTS", res.Code);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task NonExistentTenantReturnsNotFoundStatus()
    {
        var ops = new TenantOperationsActions(_store);
        var handler = new GetQuotaPolicyQueryHandler(_store, _clock, ops);
        var res = await handler.Handle(new(Guid.NewGuid(), "MAX_ADMIN_ACCOUNTS"), default);

        Assert.NotNull(res);
        Assert.Equal("NOT_FOUND", res.TenantStatus);
    }
}
