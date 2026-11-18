using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-02 Publish, archive and restore articles
public sealed class PublishArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<ArticleResponse> Publish(PublishArticleCommand request, CancellationToken ct = default) =>
        new PublishArticleCommandHandler(store, unit, unit, access, clock).Handle(request, ct);

    [Fact, UnitCase("FN-043-02", "UTCID02", "N", Pre = "Draft article at version 1", Input = "Publish with version 1",
        Return = "Article PUBLISHED, version 2; saved once; announcement queued", Exception = "None")]
    public async Task FN043_02_UTCID02_TransitionsAndPersists()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);
        unit.OnSave = store.Save;

        var result = await Publish(new(TestData.Tenant, a.ArticleId, 1));

        Assert.Equal(ArticleStatus.PUBLISHED, result.Status);
        Assert.Equal(2, result.Version);
        Assert.Equal(1, unit.Saves);
        Assert.Single(unit.Messages);
    }

    [Fact, UnitCase("FN-043-02", "UTCID07", "A", Pre = "Draft article at version 1", Input = "Publish with version 2",
        Return = "Article stays DRAFT; nothing saved or queued", Exception = "ContentStateException (stale version)")]
    public async Task FN043_02_UTCID07_RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);

        await Assert.ThrowsAsync<ContentStateException>(() => Publish(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.DRAFT, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }

    [Fact, UnitCase("FN-043-02", "UTCID04", "N", Pre = "Draft article", Input = "Legacy publish request with an obsolete notification flag",
        Return = "Article published; v2 announcement always queued without a notification switch", Exception = "None")]
    public async Task FN043_02_UTCID04_LegacyRequestCannotSuppressAnnouncement()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);
        unit.OnSave = store.Save;

        var request = System.Text.Json.JsonSerializer.Deserialize<ArticleTransitionRequest>(
            """{"version":1,"notifyMembers":false}""", new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
        await Publish(new(TestData.Tenant, a.ArticleId, request.Version));

        var message = Assert.Single(unit.Messages);
        Assert.Equal(ArticleStatus.PUBLISHED, a.Status);
        Assert.Equal(2, message.PayloadVersion);
        Assert.False(System.Text.Json.JsonDocument.Parse(message.Payload).RootElement.TryGetProperty("notifyReaders", out _));
    }
}
