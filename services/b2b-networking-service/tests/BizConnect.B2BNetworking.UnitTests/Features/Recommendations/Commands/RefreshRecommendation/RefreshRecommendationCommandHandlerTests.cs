using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Recommendations;
using BizConnect.B2BNetworking.Application.Features.Recommendations.Commands.RefreshRecommendation;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.Recommendations.Commands.RefreshRecommendation;

public sealed class RefreshRecommendationCommandHandlerTests
{
    private sealed class Package(bool enabled = true, RequestFailure? failure = null) : IB2BPackageAccess
    {
        public Task RequireAsync(object request, CancellationToken ct) => Task.CompletedTask;
        public Task RequireCompanyAsync(Guid company, CancellationToken ct) => Task.CompletedTask;
        public Task RequireConversationAsync(Guid company, Guid conversation, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> IsTenantEnabledAsync(Guid tenant, CancellationToken ct) => failure is null ? Task.FromResult(enabled) : throw failure;
    }

    private readonly RecommendationWorld _w = new();

    private Task<bool> Refresh(Guid? need = null, Package? package = null) =>
        new RefreshRecommendationCommandHandler(_w.Store, _w.Matching(), package ?? new Package(), _w.Clock, new RecommendationRefreshOptions())
            .Handle(new(new(RecommendationKey.Need, need ?? _w.Need.BusinessNeedId, _w.Tenant)), default);

    [Fact]
    public async Task DueListIsRecomputed()
    {
        Assert.True(await Refresh());

        Assert.Single(_w.Store.Saved);
        Assert.Empty(_w.Store.Failures);
    }

    [Fact]
    public async Task ListLeasedByAnotherWorkerIsSkipped()
    {
        _w.Store.Claimable = false;

        Assert.False(await Refresh());
        Assert.Equal(0, _w.Ai.Calls);
    }

    [Fact]
    public async Task DisabledPackageRecordsFailure()
    {
        await Refresh(package: new Package(enabled: false));

        Assert.Equal("B2B_PACKAGE_DISABLED", Assert.Single(_w.Store.Failures).Code);
        Assert.Empty(_w.Store.Saved);
    }

    [Fact]
    public async Task UnavailablePackageServiceRecordsItsCode()
    {
        await Refresh(package: new Package(failure: new RequestFailure(503, "PLATFORM_UNAVAILABLE")));

        Assert.Equal("PLATFORM_UNAVAILABLE", Assert.Single(_w.Store.Failures).Code);
    }

    [Fact]
    public async Task DeletedPostDropsItsList()
    {
        Assert.True(await Refresh(Guid.NewGuid()));

        Assert.Single(_w.Store.Deleted);
        Assert.Empty(_w.Store.Failures);
    }
}
