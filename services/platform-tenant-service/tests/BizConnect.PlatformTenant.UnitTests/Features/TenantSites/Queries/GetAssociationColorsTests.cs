using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantSites.Queries.GetAssociationColors;
using BizConnect.PlatformTenant.Application.Features.TenantSites;

namespace BizConnect.PlatformTenant.UnitTests.Features.TenantSites.Queries;

// FN-011-01 Search and view the association directory
public sealed class GetAssociationColorsTests
{
    private readonly FakePlatformLists _lists = new();

    private Task<AssociationColorsResponse> Read(GetAssociationColorsQuery request, CancellationToken ct = default) =>
        new GetAssociationColorsQueryHandler(_lists).Handle(request, ct);

    [Fact, UnitCase("FN-011-01", "UTCID01", "N", Pre = "Valid stored state", Input = "ACTIVE tenant id",
        Return = "Public brand identity", Exception = "None")]
    public async Task FN011_01_UTCID01_ReturnsActiveAssociationBranding()
    {
        var result = await Read(new(TestData.TenantId));

        Assert.Equal((TestData.TenantId, "Hoa Binh Association"), (result.TenantId, result.DisplayName));
    }

    [Fact, UnitCase("FN-011-01", "UTCID02", "A", Pre = "No ACTIVE association matches", Input = "Tenant id",
        Return = "No branding disclosed", Exception = "NotFoundException")]
    public async Task FN011_01_UTCID02_InactiveAssociationIsNotFound()
    {
        _lists.Tenants.Clear();

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.TenantId)));
    }

    [Fact, UnitCase("FN-011-01", "UTCID09", "A", Pre = "Valid stored state", Input = "Unknown tenant id", Return = "No branding disclosed", Exception = "NotFoundException")]
    public Task FN011_01_UTCID09_UnknownAssociationIsNotFound() => Assert.ThrowsAsync<NotFoundException>(() => Read(new(Guid.NewGuid())));
}
