using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-01 Compose, edit articles and attach files
public sealed class DeleteArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task Delete(DeleteArticleCommand request, CancellationToken ct = default) =>
        new DeleteArticleCommandHandler(store, unit, access).Handle(request, ct);

    [Fact, UnitCase("FN-043-01", "UTCID02", "N", Pre = "Draft article and published article, both at version 1", Input = "Delete each with version 1",
        Return = "Both removed (hard delete in any status); saved once per delete", Exception = "None")]
    public async Task FN043_01_UTCID02_DeletesDraftAndPublishedArticle()
    {
        var draft = store.SeedArticle();
        var published = store.SeedArticle(ArticleStatus.PUBLISHED);

        await Delete(new(TestData.Tenant, draft.ArticleId, 1));
        await Delete(new(TestData.Tenant, published.ArticleId, 1));

        Assert.Empty(store.Articles);
        Assert.Equal(2, unit.Saves);
    }
}
