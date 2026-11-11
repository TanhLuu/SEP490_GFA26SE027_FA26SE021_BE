using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationDirectory;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries;

// FN-011-01 Search and view the association directory
public sealed class GetAssociationDirectoryTests
{
    private readonly FakePlatformLists _lists = new();

    private Task<PagedResponse<AssociationDirectoryItemResponse>> Read(GetAssociationDirectoryQuery request, CancellationToken ct = default) =>
        new GetAssociationDirectoryQueryHandler(_lists).Handle(request, ct);

    [Fact, UnitCase("FN-011-01", "UTCID01", "N", Pre = "Public association 'Hoa Binh'", Input = "Association name, page 1",
        Return = "Matching public association", Exception = "None")]
    public async Task FN011_01_UTCID01_ReturnsPublicDirectoryPage()
    {
        var result = await Read(new("Hoa Binh", 1, 10));

        Assert.Equal(TestData.TenantId, Assert.Single(result.Items).TenantId);
        Assert.Equal(1, _lists.Reads);
    }

}
