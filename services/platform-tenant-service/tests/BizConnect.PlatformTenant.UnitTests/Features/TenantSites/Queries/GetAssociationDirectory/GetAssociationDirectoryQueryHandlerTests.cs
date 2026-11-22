using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationDirectory;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries.GetAssociationDirectory;

public sealed class GetAssociationDirectoryQueryHandlerTests
{
    private readonly FakePlatformLists _lists = new();

    private Task<PagedResponse<AssociationDirectoryItemResponse>> Read(GetAssociationDirectoryQuery request, CancellationToken ct = default) =>
        new GetAssociationDirectoryQueryHandler(_lists).Handle(request, ct);

    [Fact]
    public async Task ReturnsPublicDirectoryPage()
    {
        var result = await Read(new("Hoa Binh", 1, 10));

        Assert.Equal(TestData.TenantId, Assert.Single(result.Items).TenantId);
        Assert.Equal(1, _lists.Reads);
    }

}
