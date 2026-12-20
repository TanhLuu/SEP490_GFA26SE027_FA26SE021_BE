using BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.PublishArticle;

/// <summary>Only eligible drafts may be published and announced.</summary>
[Trait("Scope", "Core")]
public sealed class PublishArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<ArticleResponse> Publish(PublishArticleCommand request, CancellationToken ct = default) =>
        new PublishArticleCommandHandler(store, unit, unit, access, clock).Handle(request, ct);

    [Trait("Type", "N")]
    [Fact]
    public async Task TransitionsAndPersists()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);
        unit.OnSave = store.Save;

        var result = await Publish(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Equal(ArticleStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, unit.Saves);
        Assert.Single(unit.Messages);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);

        await Assert.ThrowsAsync<ContentStateException>(() => Publish(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.DRAFT, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }
}
