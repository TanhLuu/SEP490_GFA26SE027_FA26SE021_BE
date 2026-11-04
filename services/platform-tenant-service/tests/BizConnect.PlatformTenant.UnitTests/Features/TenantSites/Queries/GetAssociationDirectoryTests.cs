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

    [Fact, UnitCase("FN-011-01", "UTCID03", "N", Pre = "Valid stored state", Input = "Association name, page 1",
        Return = "Matching public association", Exception = "None")]
    public async Task FN011_01_UTCID03_ReturnsPublicDirectoryPage()
    {
        var result = await Read(new("Hoa Binh", 1, 10));

        Assert.Equal(TestData.TenantId, Assert.Single(result.Items).TenantId);
        Assert.Equal(1, _lists.Reads);
    }

    [Fact, UnitCase("FN-011-01", "UTCID04", "B", Pre = "Valid stored state", Input = "Page size 101",
        Return = "No directory query", Exception = "ApplicationValidationException")]
    public async Task FN011_01_UTCID04_RejectsOversizedPageBeforeLookup()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Read(new(null, 1, 101)));
        Assert.Equal(0, _lists.Reads);
    }

    [Fact, UnitCase("FN-011-01", "UTCID05", "B", Pre = "Valid stored state", Input = "Page 0", Return = "No directory query", Exception = "ApplicationValidationException")]
    public async Task FN011_01_UTCID05_PageZeroIsRejected()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Read(new(null, 0, 10)));
        Assert.Equal(0, _lists.Reads);
    }

    [Fact, UnitCase("FN-011-01", "UTCID06", "B", Pre = "Valid stored state", Input = "Page size 100 (the maximum)", Return = "Directory page", Exception = "None")]
    public async Task FN011_01_UTCID06_MaximumPageSizeIsAllowed() => Assert.Single((await Read(new(null, 1, 100))).Items);

    [Fact, UnitCase("FN-011-01", "UTCID07", "B", Pre = "Valid stored state", Input = "Search text of 201 characters (max 200)", Return = "No directory query", Exception = "ApplicationValidationException")]
    public async Task FN011_01_UTCID07_SearchOver200IsRejected()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Read(new(new string('a', 201), 1, 10)));
        Assert.Equal(0, _lists.Reads);
    }

    [Fact, UnitCase("FN-011-01", "UTCID08", "N", Pre = "No association name contains the text", Input = "Search 'Khong ton tai'", Return = "Empty page", Exception = "None")]
    public async Task FN011_01_UTCID08_NoMatchGivesEmptyPage() => Assert.Empty((await Read(new("Khong ton tai", 1, 10))).Items);
}
