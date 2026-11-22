using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.CreateArticle;

public sealed class CreateArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Create(CreateArticleCommand request, CancellationToken ct = default) =>
        new CreateArticleCommandHandler(store, unit, actor, access, clock, store).Handle(request, ct);

    [Fact]
    public async Task StoresDraft()
    {
        var result = await Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC)));

        Assert.Equal("News", result.Title);
        Assert.Equal(ArticleStatus.DRAFT, result.Status);
        Assert.Single(store.Articles);
        Assert.Equal(1, unit.Saves);
        Assert.Equal(CommunityPermissions.CONTENT_MANAGE, Assert.Single(access.Calls).Permission);
    }

    [Fact]
    public async Task MemberWithoutManagePermissionIsRefused()
    {
        access.Failure = new ForbiddenException();

        await Assert.ThrowsAsync<ForbiddenException>(() => Create(new(TestData.Tenant, new("News", "Body", ContentVisibility.PUBLIC))));
        Assert.Empty(store.Articles);
        Assert.Equal(0, unit.Saves);
    }
}
