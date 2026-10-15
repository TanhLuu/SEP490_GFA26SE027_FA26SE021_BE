using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.BusinessNeeds;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class RecommendedPostTests
{
    [Fact]
    public async Task RecipientReadsMatchedPostsWithoutCreatingConnections()
    {
        var company = Guid.NewGuid(); var tenant = Guid.NewGuid(); var store = new Store();
        var handler = new RecommendedPostHandler(store, new Actor(company, "BUSINESS_OWNER"), new Clock());
        var result = await handler.Handle(new(company, tenant), default);
        Assert.Single(result.Items); Assert.Equal(company, store.Read?.CompanyId); Assert.Equal(tenant, store.Read?.TenantId);
    }

    [Theory]
    [InlineData("ASSOCIATION_ADMIN")]
    [InlineData("CUSTOM")]
    public async Task AssociationCannotReadMatchingAsABusiness(string role)
    {
        var company = Guid.NewGuid(); var store = new Store();
        var handler = new RecommendedPostHandler(store, new Actor(company, role), new Clock());
        Assert.Equal(403, (await Assert.ThrowsAsync<RequestFailure>(() => handler.Handle(new(company, Guid.NewGuid()), default))).Status);
        Assert.Null(store.Read);
    }

    private sealed record Actor(Guid? CompanyId, string? Role) : ICurrentActor
    {
        public Guid? AccountId => Guid.NewGuid();
        public string? ScopeType => "COMPANY";
        public Guid? TenantId => null;
        public IReadOnlySet<string> Permissions => new HashSet<string>();
    }
    private sealed class Clock : IClock { public DateTimeOffset UtcNow => DateTimeOffset.UtcNow; }
    private sealed class Store : IRecommendedPostRepository
    {
        public GetRecommendedPostsQuery? Read { get; private set; }
        public Task<PagedResult<RecommendedPostView>> ListAsync(GetRecommendedPostsQuery query, DateTimeOffset now, CancellationToken ct)
        {
            Read = query;
            return Task.FromResult(new PagedResult<RecommendedPostView>([new(Guid.NewGuid(), Guid.NewGuid(), "Supplier", "ERP", "ERP for factories", "SELL", now)], 1, 20, 1));
        }
    }
}
