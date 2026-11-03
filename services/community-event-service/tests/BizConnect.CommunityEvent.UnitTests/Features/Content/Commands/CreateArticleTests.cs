using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-01 Compose news and attach media
public sealed class CreateArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Create(CreateArticleCommand request, CancellationToken ct = default) =>
        new CreateArticleCommandHandler(store, unit, actor, access, clock, store).Handle(request, ct);

    [Fact, UnitCase("FN-043-01", "UTCID04", "N", Pre = "Valid stored state", Input = "CreateArticle: stores Draft",
        Return = "Stores Draft", Exception = "None")]
    public async Task FN043_01_UTCID04_StoresDraft()
    {
        var result = await Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC)));

        Assert.Equal("News", result.Title);
        Assert.Equal(ArticleStatus.DRAFT, result.Status);
        Assert.Single(store.Articles);
        Assert.Equal(1, unit.Saves);
        Assert.Equal(CommunityPermissions.CONTENT_MANAGE, Assert.Single(access.Calls).Permission);
    }
}
