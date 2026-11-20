using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationColors;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries.GetAssociationColors;

public sealed class GetAssociationColorsQueryHandlerTests
{
    private readonly FakePlatformLists _lists = new();

    private Task<AssociationColorsResponse> Read(GetAssociationColorsQuery request, CancellationToken ct = default) =>
        new GetAssociationColorsQueryHandler(_lists).Handle(request, ct);

    [Fact]
    public async Task InactiveAssociationIsNotFound()
    {
        _lists.Tenants.Clear();

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.TenantId)));
    }

}
