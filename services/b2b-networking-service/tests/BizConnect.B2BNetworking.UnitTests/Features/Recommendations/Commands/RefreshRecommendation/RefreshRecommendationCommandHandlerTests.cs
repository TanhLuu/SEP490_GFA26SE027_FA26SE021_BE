using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RefreshRecommendation;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.RefreshRecommendation;

/// <summary>
/// Background refresh processes one due recommendation list under a lease. The handler skips leased lists, checks
/// tenant package entitlement, recomputes through matching, records failure codes for package/server/unexpected
/// errors and changed evidence, deletes lists whose need is gone or out of scope, and never records cancellation.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RefreshRecommendationCommandHandlerTests
{
    private readonly RecommendationWorld _w = new();

    private RecommendationKey Key => new(RecommendationKey.Need, _w.Need.BusinessNeedId, _w.Tenant);

    private Task<bool> Refresh(PackageAccess? package = null, RecommendationRefreshOptions? options = null,
        RecommendationKey? key = null) =>
        new RefreshRecommendationCommandHandler(_w.Store, _w.Matching(), package ?? new PackageAccess(), _w.Clock,
            options ?? new RecommendationRefreshOptions()).Handle(new(key ?? Key), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task DueListIsClaimedRecomputedAndSaved()
    {
        var options = new RecommendationRefreshOptions { LeaseSeconds = 120 };

        Assert.True(await Refresh(options: options));

        var claim = Assert.Single(_w.Store.Claims);
        Assert.Equal((Key, TimeSpan.FromSeconds(120)), claim);
        Assert.Equal(Key, Assert.Single(_w.Store.Saved));
        Assert.Empty(_w.Store.Failures);
        Assert.Empty(_w.Store.Deleted);
        Assert.Equal(1, _w.Ai.Calls);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DisabledTenantPackageFailsList()
    {
        var package = new PackageAccess(enabled: false);

        Assert.True(await Refresh(package));

        Assert.Equal((Key, "B2B_PACKAGE_DISABLED"), Assert.Single(_w.Store.Failures));
        Assert.Equal(0, _w.Ai.Calls);
        Assert.Empty(_w.Store.Saved);
        Assert.Empty(_w.Store.Deleted);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task MissingNeedDeletesList()
    {
        _w.NeedByIdFailure = new RequestFailure(404, "MATCHING_NEED_NOT_FOUND");

        Assert.True(await Refresh());

        Assert.Equal(Key, Assert.Single(_w.Store.Deleted));
        Assert.Empty(_w.Store.Failures);
        Assert.Empty(_w.Store.Saved);
        Assert.Equal(0, _w.Ai.Calls);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EvidenceChangedDuringRankingIsRecordedForRetryNotDeleted()
    {
        _w.Ai.OnRecommend = () => _w.Need.Version++;

        Assert.True(await Refresh());

        Assert.Equal((Key, "RECOMMENDATION_CHANGED"), Assert.Single(_w.Store.Failures));
        Assert.Empty(_w.Store.Deleted);
        Assert.Empty(_w.Store.Saved);
        Assert.Equal(1, _w.Ai.Calls);
    }
}
