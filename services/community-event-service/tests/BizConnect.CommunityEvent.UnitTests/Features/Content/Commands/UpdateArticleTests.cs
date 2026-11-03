using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.UpdateArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-01 Compose news and attach media
public sealed class UpdateArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();
    private readonly TestActor actor = new();

    private Task<ArticleResponse> Update(UpdateArticleCommand request, CancellationToken ct = default) =>
        new UpdateArticleCommandHandler(store, unit, access, clock, actor, store, store).Handle(request, ct);

    [Fact, UnitCase("FN-043-01", "UTCID06", "N", Pre = "Valid stored state", Input = "UpdateArticle: captures Revision Before Edit",
        Return = "Captures Revision Before Edit", Exception = "None")]
    public async Task FN043_01_UTCID06_CapturesRevisionBeforeEdit()
    {
        var a = store.SeedArticle();
        unit.OnSave = store.Save;

        var result = await Update(new(TestData.Tenant, a.ArticleId, new(1, new("Edited", "New body", ContentVisibility.PUBLIC))));

        Assert.Equal("Edited", result.Title);
        Assert.Equal(2, result.Version);
        var old = Assert.Single(store.Revisions);

        Assert.Contains("Business news", old.Snapshot);
        Assert.Equal(1, old.Version);
        Assert.Equal(1, unit.Saves);
    }
}
