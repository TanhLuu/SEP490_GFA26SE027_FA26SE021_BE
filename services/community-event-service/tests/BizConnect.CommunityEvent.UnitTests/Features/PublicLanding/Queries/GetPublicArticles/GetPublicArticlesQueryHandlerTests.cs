using BizConnect.Caching;
using BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicArticles;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.PublicLanding.Queries.GetPublicArticles;

public sealed class GetPublicArticlesQueryHandlerTests
{
    /// <summary>Keeps loaded values per scope, feature and identity, like the Redis read cache between writes.</summary>
    private sealed class MemoryReadCache : IReadCache
    {
        private readonly Dictionary<string, object?> values = [];
        public async Task<T> ReadAsync<T>(string scope, string feature, object identity, int defaultSeconds,
            Func<CancellationToken, Task<T>> source, CancellationToken ct)
        {
            var key = $"{scope}|{feature}|{RedisRuntime.Hash(identity)}";
            if (values.TryGetValue(key, out var hit)) return (T)hit!;
            var value = await source(ct);
            values[key] = value;
            return value;
        }
    }

    [Fact]
    public async Task RejectsPageSizeBeyondPublicLimit()
    {
        var store = new PublicLandingStore();

        await Assert.ThrowsAsync<ArgumentException>(() => new GetPublicArticlesQueryHandler(store).Handle(new(TestData.Tenant, 1, 31), default));
        Assert.Null(store.Page);
    }
}
