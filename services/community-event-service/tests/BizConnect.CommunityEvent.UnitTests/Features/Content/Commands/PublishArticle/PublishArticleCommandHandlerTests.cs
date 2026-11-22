using BizConnect.CommunityEvent.Application.Features.Content.Commands.PublishArticle;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.PublishArticle;

public sealed class PublishArticleCommandHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestClock clock = new();

    private Task<ArticleResponse> Publish(PublishArticleCommand request, CancellationToken ct = default) =>
        new PublishArticleCommandHandler(store, unit, unit, access, clock).Handle(request, ct);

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

    [Fact]
    public async Task RejectsStaleVersion()
    {
        var a = store.SeedArticle(ArticleStatus.DRAFT);

        await Assert.ThrowsAsync<ContentStateException>(() => Publish(new(TestData.Tenant, a.ArticleId, 2)));
        Assert.Equal(ArticleStatus.DRAFT, a.Status);
        Assert.Empty(unit.Messages);
        Assert.Equal(0, unit.Saves);
    }

    [Fact]
    public async Task LegacyRequestCannotSuppressAnnouncement()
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
