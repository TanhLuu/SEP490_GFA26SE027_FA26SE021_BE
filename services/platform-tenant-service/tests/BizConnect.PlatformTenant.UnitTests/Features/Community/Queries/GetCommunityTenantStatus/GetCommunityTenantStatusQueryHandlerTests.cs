using BizConnect.PlatformTenant.Application.Features.Community.Queries;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.Community.Queries.GetCommunityTenantStatus;

public sealed class GetCommunityTenantStatusQueryHandlerTests
{
    private readonly FakeTenantStore _store = new();

    private Task<CommunityTenantStatus> Read(Guid tenant) =>
        new GetCommunityTenantStatusQueryHandler(_store, new TestClock()).Handle(new(tenant), default);

    [Theory]
    [InlineData(TenantStatus.ACTIVE)]
    [InlineData(TenantStatus.SUSPENDED)]
    public async Task ReturnsCurrentStatusOfAssociation(TenantStatus status)
    {
        _store.Row = TestData.Tenant(status);

        var result = await Read(TestData.TenantId);

        Assert.Equal(status.ToString(), result.TenantStatus);
    }

    [Fact]
    public async Task UnknownAssociationIsNotFound()
    {
        var result = await Read(Guid.NewGuid());

        Assert.Equal("NOT_FOUND", result.TenantStatus);
    }

    [Fact]
    public async Task StatusIsValidForTenSeconds()
    {
        _store.Row = TestData.Tenant();

        var result = await Read(TestData.TenantId);

        Assert.Equal(TestData.Now, result.EvaluatedAt);
        Assert.Equal(TestData.Now.AddSeconds(10), result.ValidUntil);
    }
}
