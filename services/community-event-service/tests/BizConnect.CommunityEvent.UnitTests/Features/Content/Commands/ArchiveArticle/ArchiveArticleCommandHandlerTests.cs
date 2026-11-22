using BizConnect.CommunityEvent.Application.Features.Content.Commands.ArchiveArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.ArchiveArticle;

public sealed class ArchiveArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<ArticleResponse> Archive(ArchiveArticleCommand request, CancellationToken ct = default) =>
        new ArchiveArticleCommandHandler(store, unit, unit, access, clock).Handle(request, ct);

    [Fact]
    public async Task TransitionsAndPersists()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);
        unit.OnSave = store.Save;

        var result = await Archive(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Equal(ArticleStatus.ARCHIVED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, unit.Saves);
        Assert.Single(unit.Messages);
    }

    [Fact]
    public async Task RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.PUBLISHED);

        await Assert.ThrowsAsync<ContentStateException>(() => Archive(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.PUBLISHED, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }
}
