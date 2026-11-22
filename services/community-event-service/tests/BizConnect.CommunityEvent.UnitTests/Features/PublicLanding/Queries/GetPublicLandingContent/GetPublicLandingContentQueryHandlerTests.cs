using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.PublicLanding;
using BizConnect.CommunityEvent.Application.Features.PublicLanding.Queries.GetPublicLandingContent;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.PublicLanding.Queries.GetPublicLandingContent;

public sealed class GetPublicLandingContentQueryHandlerTests
{
    private sealed class Landing : IPublicLandingStore
    {
        public (int Events, int Articles)? Asked;
        public Task<PublicLandingContent> ReadAsync(Guid tenantId, int events, int articles, CancellationToken ct)
        {
            Asked = (events, articles);
            return Task.FromResult(new PublicLandingContent(tenantId, [], []));
        }
        public Task<PageResult<PublicArticle>> ArticlesAsync(Guid tenantId, int page, int pageSize, CancellationToken ct) => throw new NotSupportedException();
    }

    private readonly Landing store = new();

    private Task<PublicLandingContent> Read(int events, int articles) =>
        new GetPublicLandingContentQueryHandler(store).Handle(new(TestData.Tenant, events, articles), default);

    [Fact]
    public async Task ReturnsLandingContentOfAssociation()
    {
        var content = await Read(3, 4);

        Assert.Equal(TestData.Tenant, content.TenantId);
        Assert.Equal((3, 4), store.Asked);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(13, 12)]
    public async Task LimitsAreClampedToTwelve(int requested, int used)
    {
        await Read(requested, requested);

        Assert.Equal((used, used), store.Asked);
    }
}
