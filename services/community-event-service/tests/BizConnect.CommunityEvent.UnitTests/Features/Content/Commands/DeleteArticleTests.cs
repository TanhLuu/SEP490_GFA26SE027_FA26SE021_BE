using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.DeleteArticle;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-01 Compose news and attach media
public sealed class DeleteArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();

    private Task Delete(DeleteArticleCommand request, CancellationToken ct = default) =>
        new DeleteArticleCommandHandler(store, unit, access).Handle(request, ct);

    [Fact, UnitCase("FN-043-01", "UTCID05", "N", Pre = "Valid stored state", Input = "DeleteArticle: deletes Draft",
        Return = "Deletes Draft", Exception = "None")]
    public async Task FN043_01_UTCID05_DeletesDraft()
    {
        var a = store.SeedArticle();

        await Delete(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Empty(store.Articles);
        Assert.Equal(1, unit.Saves);
    }
}
