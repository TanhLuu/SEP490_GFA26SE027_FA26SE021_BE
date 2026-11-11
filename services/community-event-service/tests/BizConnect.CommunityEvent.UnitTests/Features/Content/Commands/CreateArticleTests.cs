using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-01 Compose, edit articles and attach files
public sealed class CreateArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Create(CreateArticleCommand request, CancellationToken ct = default) =>
        new CreateArticleCommandHandler(store, unit, actor, access, clock, store).Handle(request, ct);

    [Fact, UnitCase("FN-043-01", "UTCID01", "N", Pre = "AA with CONTENT_MANAGE", Input = "Create article 'News', PUBLIC",
        Return = "Draft stored with status DRAFT; saved once", Exception = "None")]
    public async Task FN043_01_UTCID01_StoresDraft()
    {
        var result = await Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC)));

        Assert.Equal("News", result.Title);
        Assert.Equal(ArticleStatus.DRAFT, result.Status);
        Assert.Single(store.Articles);
        Assert.Equal(1, unit.Saves);
        Assert.Equal(CommunityPermissions.CONTENT_MANAGE, Assert.Single(access.Calls).Permission);
    }
}
