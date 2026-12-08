using BizConnect.CommunityEvent.Application.Features.Content.Commands.RestoreArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.RestoreArticle;

public sealed class RestoreArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Restore(RestoreArticleCommand request, CancellationToken ct = default) =>
        new RestoreArticleCommandHandler(store, store, unit, access, clock, actor).Handle(request, ct);

    [Fact]
    public async Task TransitionsAndPersists()
    {
        var a = store.SeedArticle(ArticleStatus.ARCHIVED);
        unit.OnSave = store.Save;

        var result = await Restore(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Equal(ArticleStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, unit.Saves);
        Assert.Single(store.Revisions);
    }

    [Fact]
    public async Task UnknownArticleIsNotFound()
    {
        await Assert.ThrowsAsync<BizConnect.CommunityEvent.Application.Common.NotFoundException>(() => Restore(new(TestData.Tenant, Guid.NewGuid(), 1)));
    }

    [Fact]
    public async Task StaleVersionIsRejected()
    {
        var a = store.SeedArticle(ArticleStatus.ARCHIVED);
        await Assert.ThrowsAsync<ContentStateException>(() => Restore(new(TestData.Tenant, a.ArticleId, 99)));
    }
}
