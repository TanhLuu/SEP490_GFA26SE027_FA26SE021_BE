using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class ContentApiTests
{
    private static ArticleWriteRequest Write(string visibility = "PUBLIC", IReadOnlyList<AudienceTarget>? audiences = null,
        Guid? categoryId = null, IReadOnlyList<MediaMetadata>? media = null) =>
        new("Article title", "Private full body", visibility, categoryId, "Summary only", audiences, media);

    private static async Task<T> Read<T>(HttpResponseMessage response, HttpStatusCode status = HttpStatusCode.OK)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {status}, got {response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }
    private static async Task<ArticleResponse> Create(HttpClient client, ContentTestHost host, ArticleWriteRequest? request = null) =>
        await Read<ArticleResponse>(await client.PostAsJsonAsync(host.Articles, request ?? Write()), HttpStatusCode.Created);
    private static async Task<ArticleResponse> Publish(HttpClient client, ContentTestHost host, ArticleResponse article) =>
        await Read<ArticleResponse>(await client.PostAsJsonAsync($"{host.Articles}/{article.ArticleId}/publish", new ArticleTransitionRequest(article.Version)));

    [Fact]
    public async Task CategoryCrudUniquenessAndTenantBoundaries()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var category = await Read<CategoryResponse>(await client.PostAsJsonAsync(host.Categories, new CategoryWriteRequest("News")), HttpStatusCode.Created);
        Assert.Equal("ACTIVE", category.Status);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync(host.Categories, new CategoryWriteRequest("News"))).StatusCode);
        var otherTenant = Guid.NewGuid();
        using var other = host.Client(tenant: otherTenant);
        Assert.Equal(HttpStatusCode.Created, (await other.PostAsJsonAsync($"/api/tenants/{otherTenant}/content/categories", new CategoryWriteRequest("News"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(host.Categories)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/tenants/{otherTenant}/content/categories/{category.CategoryId}")).StatusCode);
        var edited = await Read<CategoryResponse>(await client.PutAsJsonAsync($"{host.Categories}/{category.CategoryId}", new CategoryWriteRequest("Updated", "description")));
        Assert.Equal("Updated", edited.Name);
        var inactive = await Read<CategoryResponse>(await client.PostAsync($"{host.Categories}/{category.CategoryId}/deactivate", null));
        Assert.Equal("INACTIVE", inactive.Status);
        var page = await Read<PageResult<CategoryResponse>>(await client.GetAsync(host.Categories + "?pageSize=1"));
        Assert.Single(page.Items);
        await using var db = host.NewDb();
        Assert.Equal(2, await db.ContentCategories.CountAsync());
    }

    [Fact]
    public async Task AuthorAndTenantCannotBeSpoofedAndIdsDoNotLeakAcrossRoutes()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var article = await Read<ArticleResponse>(await client.PostAsJsonAsync(host.Articles, new
        {
            title = "Trusted",
            body = "Body",
            visibility = "PUBLIC",
            authorAccountId = Guid.NewGuid(),
            tenantId = Guid.NewGuid(),
            articleId = Guid.NewGuid(),
            version = 999,
            status = "PUBLISHED",
            publishedAt = DateTimeOffset.UtcNow
        }), HttpStatusCode.Created);
        Assert.Equal(host.Account, article.AuthorAccountId);
        Assert.Equal(host.Tenant, article.TenantId);
        Assert.Equal(1, article.Version);
        Assert.Equal("DRAFT", article.Status);
        Assert.Null(article.PublishedAt);
        var tenantB = Guid.NewGuid();
        using var other = host.Client(tenant: tenantB);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"{host.Articles}/{article.ArticleId}")).StatusCode);
        var response = await other.GetAsync($"/api/tenants/{tenantB}/articles/{article.ArticleId}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("another tenant", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/tenants/{tenantB}/content/feed/{article.ArticleId}")).StatusCode);
    }

    [Theory]
    [InlineData("cross")]
    [InlineData("inactive")]
    public async Task InvalidCategoryAssignmentIsRejected(string kind)
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        await using var db = host.NewDb();
        var category = ContentCategory.Create(kind == "cross" ? Guid.NewGuid() : host.Tenant, "Category", null, DateTimeOffset.UtcNow);
        if (kind == "inactive") category.Deactivate();
        db.Add(category);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(host.Articles, Write(categoryId: category.CategoryId))).StatusCode);
        Assert.Empty(await db.Articles.ToListAsync());
    }

    [Theory]
    [InlineData("PUBLIC")]
    [InlineData("MEMBERS_ONLY")]
    public async Task NonTargetedContentHasNoFakeAudience(string visibility)
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var article = await Create(client, host, Write(visibility));
        Assert.Empty(article.Audiences);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(host.Articles, Write(visibility, [new("ACCOUNT", host.Account)]))).StatusCode);
        await using var db = host.NewDb();
        Assert.Empty(await db.ArticleAudiences.ToListAsync());
    }

    [Theory]
    [InlineData("ACCOUNT")]
    [InlineData("COMPANY")]
    [InlineData("MEMBERSHIP_TIER")]
    [InlineData("ORGANIZATION_UNIT")]
    public async Task TargetedAudiencePersistsAndControlsConsumerDetailAndList(string type)
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var target = type == "ACCOUNT" ? host.Account : type == "COMPANY" ? host.Company : Guid.NewGuid();
        var draft = await Create(client, host, Write("TARGETED", [new(type, target)]));
        Assert.Equal(type, Assert.Single(draft.Audiences).AudienceType);
        var article = await Publish(client, host, draft);
        using var denied = host.Client("BUSINESS_OWNER", account: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.NotFound, (await denied.GetAsync($"{host.Feed}/{article.ArticleId}")).StatusCode);
        var empty = await Read<PageResult<ArticleSummary>>(await denied.GetAsync(host.Feed));
        Assert.Empty(empty.Items);
        host.Membership.Active = true;
        host.Membership.TierIds = type == "MEMBERSHIP_TIER" ? [target] : [];
        host.Membership.UnitIds = type == "ORGANIZATION_UNIT" ? [target] : [];
        using var allowed = host.Client("BUSINESS_OWNER");
        Assert.Equal(HttpStatusCode.OK, (await allowed.GetAsync($"{host.Feed}/{article.ArticleId}")).StatusCode);
        Assert.Single((await Read<PageResult<ArticleSummary>>(await allowed.GetAsync(host.Feed))).Items);
        if (type != "ACCOUNT")
        {
            host.Membership.Unavailable = true;
            Assert.Equal(HttpStatusCode.ServiceUnavailable, (await allowed.GetAsync($"{host.Feed}/{article.ArticleId}")).StatusCode);
        }
    }

    [Fact]
    public async Task TargetedRequiresUniqueValidatedAudienceAndCannotBeReadByGuessing()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(host.Articles, Write("TARGETED"))).StatusCode);
        var target = new AudienceTarget("ACCOUNT", Guid.NewGuid());
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(host.Articles, Write("TARGETED", [target, target]))).StatusCode);
        host.Membership.ValidAudience = false;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(host.Articles, Write("TARGETED", [target]))).StatusCode);
        host.Membership.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync(host.Articles, Write("TARGETED", [target]))).StatusCode);
        await using var db = host.NewDb();
        Assert.Empty(await db.Articles.ToListAsync());
    }

    [Fact]
    public async Task MediaRoundTripAndDraftReplacementAreAtomicAndVersioned()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var article = await Create(client, host, Write("TARGETED", [new("ACCOUNT", host.Account)], media:
            [new("IMAGE", "image.png", "tenant/image.png", SortOrder: 2), new("VIDEO_LINK", ExternalUrl: "https://example.com/video", SortOrder: 1)]));
        Assert.Equal("VIDEO_LINK", article.Media[0].MediaType);
        var update = new ArticleUpdateRequest(article.Version, Write(media: [new("FILE", "file.pdf", "tenant/file.pdf", SortOrder: 5)]));
        var changed = await Read<ArticleResponse>(await client.PutAsJsonAsync($"{host.Articles}/{article.ArticleId}", update));
        Assert.Equal(2, changed.Version);
        Assert.Empty(changed.Audiences);
        Assert.Equal(5, Assert.Single(changed.Media).SortOrder);
        await using var db = host.NewDb();
        Assert.Empty(await db.ArticleAudiences.ToListAsync());
        Assert.Single(await db.ArticleMedia.ToListAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{host.Articles}/{article.ArticleId}", update)).StatusCode);
        host.Membership.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PutAsJsonAsync($"{host.Articles}/{article.ArticleId}",
            new ArticleUpdateRequest(changed.Version, Write("TARGETED", [new("ACCOUNT", host.Account)])))).StatusCode);
        db.ChangeTracker.Clear();
        var stored = await db.Articles.Include(x => x.Media).Include(x => x.Audiences).SingleAsync();
        Assert.Equal("PUBLIC", stored.Visibility);
        Assert.Equal(2, stored.Version);
        Assert.Single(stored.Media);
        Assert.Empty(stored.Audiences);
    }

    [Fact]
    public async Task LifecycleConcurrencyPublicationAndOutboxArePersisted()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var draft = await Create(client, host);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{host.Feed}/{draft.ArticleId}")).StatusCode);
        Assert.Empty((await Read<PageResult<ArticleSummary>>(await client.GetAsync(host.Feed))).Items);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{host.Articles}/{draft.ArticleId}/archive", new ArticleTransitionRequest(draft.Version))).StatusCode);
        var published = await Publish(client, host, draft);
        Assert.NotNull(published.PublishedAt);
        Assert.Equal(2, published.Version);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{host.Articles}/{draft.ArticleId}/archive", new ArticleTransitionRequest(1))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{host.Articles}/{draft.ArticleId}/publish", new ArticleTransitionRequest(1))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync($"{host.Articles}/{draft.ArticleId}/publish", new ArticleTransitionRequest(2))).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await client.PutAsJsonAsync($"{host.Articles}/{draft.ArticleId}", new ArticleUpdateRequest(2, Write()))).StatusCode);
        var archived = await Read<ArticleResponse>(await client.PostAsJsonAsync($"{host.Articles}/{draft.ArticleId}/archive", new ArticleTransitionRequest(2)));
        Assert.Equal("ARCHIVED", archived.Status);
        Assert.Equal(3, archived.Version);
        Assert.Equal(published.PublishedAt, archived.PublishedAt);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{host.Feed}/{draft.ArticleId}")).StatusCode);
        Assert.Empty((await Read<PageResult<ArticleSummary>>(await client.GetAsync(host.Feed))).Items);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{host.Articles}/{draft.ArticleId}")).StatusCode);
        await using var db = host.NewDb();
        var events = await db.OutboxMessages.ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.Single(events, x => x.EventType == "CommunityArticlePublished");
        Assert.Single(events, x => x.EventType == "CommunityArticleArchived");
        Assert.All(events, e =>
        {
            Assert.Equal("PENDING", e.Status);
            Assert.Null(e.PublishedAt);
            Assert.Equal(1, e.PayloadVersion);
            Assert.DoesNotContain("Private full body", e.Payload);
            using var payload = JsonDocument.Parse(e.Payload);
            Assert.Equal(host.Tenant, payload.RootElement.GetProperty("tenantId").GetGuid());
            Assert.Equal(draft.ArticleId, payload.RootElement.GetProperty("articleId").GetGuid());
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailureAfterOutboxInsertRollsBackPublicationOrArchive(bool archive)
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var article = await Create(client, host);
        if (archive) article = await Publish(client, host, article);
        host.Sql.FailAfterOutboxInsert = true;
        var response = await client.PostAsJsonAsync($"{host.Articles}/{article.ArticleId}/{(archive ? "archive" : "publish")}", new ArticleTransitionRequest(article.Version));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("Injected", await response.Content.ReadAsStringAsync());
        await using var db = host.NewDb();
        var stored = await db.Articles.SingleAsync();
        Assert.Equal(article.Status, stored.Status);
        Assert.Equal(article.Version, stored.Version);
        Assert.Equal(article.PublishedAt, stored.PublishedAt);
        Assert.Equal(archive ? 1 : 0, await db.OutboxMessages.CountAsync());
    }

    [Fact]
    public async Task PublicNeedsAuthenticationButNoMembershipAndMembersOnlyFailsClosed()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var publicArticle = await Publish(client, host, await Create(client, host));
        var members = await Publish(client, host, await Create(client, host, Write("MEMBERS_ONLY")));
        using var consumer = host.Client("BUSINESS_OWNER", tenant: Guid.NewGuid());
        Assert.Equal(HttpStatusCode.OK, (await consumer.GetAsync($"{host.Feed}/{publicArticle.ArticleId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await consumer.GetAsync($"{host.Feed}/{members.ArticleId}")).StatusCode);
        host.Membership.Active = true;
        Assert.Equal(HttpStatusCode.OK, (await consumer.GetAsync($"{host.Feed}/{members.ArticleId}")).StatusCode);
        host.Membership.WrongContext = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await consumer.GetAsync($"{host.Feed}/{members.ArticleId}")).StatusCode);
        host.Membership.WrongContext = false;
        host.Membership.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await consumer.GetAsync($"{host.Feed}/{members.ArticleId}")).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await consumer.GetAsync(host.Feed)).StatusCode);
        Assert.Single((await Read<PageResult<ArticleSummary>>(await consumer.GetAsync(host.Feed + "?visibility=PUBLIC"))).Items);
        consumer.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await consumer.GetAsync($"{host.Feed}/{publicArticle.ArticleId}")).StatusCode);
    }

    [Theory]
    [InlineData("CUSTOM", false, "TENANT", false)]
    [InlineData("CUSTOM", true, "TENANT", true)]
    [InlineData("CUSTOM", true, "UNIT", false)]
    [InlineData("BUSINESS_OWNER", true, "TENANT", false)]
    [InlineData("SUPER_ADMIN", true, "TENANT", false)]
    public async Task ManagementPermissionAndUnitScopeAreFailClosed(string role, bool permission, string scope, bool allowed)
    {
        await using var host = new ContentTestHost();
        using var initial = await host.InitializeAsync();
        using var client = host.Client(role, permission: permission, scope: scope, unit: Guid.NewGuid());
        Assert.Equal(allowed ? HttpStatusCode.Created : HttpStatusCode.Forbidden,
            (await client.PostAsJsonAsync(host.Articles, Write())).StatusCode);
    }

    [Fact]
    public async Task PaginationFiltersAndSummaryProjectionExecuteInSql()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        for (var i = 0; i < 4; i++) await Publish(client, host, await Create(client, host));
        await Create(client, host);
        host.Sql.Commands.Clear();
        var page = await Read<PageResult<ArticleSummary>>(await client.GetAsync(host.Articles + "?status=PUBLISHED&visibility=PUBLIC&page=2&pageSize=2"));
        Assert.Equal(4, page.TotalCount);
        Assert.Equal(2, page.Items.Count);
        var sql = Assert.Single(host.Sql.Commands, s => s.Contains("LIMIT") && s.Contains("FROM \"articles\""));
        Assert.Contains("OFFSET", sql);
        Assert.Contains("WHERE", sql);
        Assert.DoesNotContain("\"body\"", sql);
        Assert.DoesNotContain("article_media", sql);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(host.Articles + "?pageSize=101")).StatusCode);
        host.Sql.Commands.Clear();
        Assert.Equal(2, (await Read<PageResult<ArticleSummary>>(await client.GetAsync(host.Feed + "?pageSize=2"))).Items.Count);
        Assert.Contains(host.Sql.Commands, s => s.Contains("LIMIT") && s.Contains("PUBLISHED"));
    }

    [Fact]
    public async Task OpenApiContainsOnlyIntendedContentOperations()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var document = await Read<JsonElement>(await client.GetAsync("/swagger/v1/swagger.json"));
        var paths = document.GetProperty("paths");
        foreach (var path in new[] { "/api/tenants/{tenantId}/articles", "/api/tenants/{tenantId}/articles/{articleId}/publish",
                     "/api/tenants/{tenantId}/articles/{articleId}/archive", "/api/tenants/{tenantId}/content/categories",
                     "/api/tenants/{tenantId}/content/feed", "/api/tenants/{tenantId}/content/feed/{articleId}" })
            Assert.True(paths.TryGetProperty(path, out _), path);
        Assert.All(paths.EnumerateObject(), path => Assert.False(path.Value.TryGetProperty("delete", out _)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChildInsertFailureRollsBackCreateOrDraftReplacement(bool update)
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        ArticleResponse? original = null;
        if (update) original = await Create(client, host, Write("TARGETED", [new("ACCOUNT", host.Account)],
            media: [new("FILE", ObjectKey: "original/file")]));
        host.Sql.FailAfterInsertTable = "article_media";
        var request = Write("TARGETED", [new("ACCOUNT", Guid.NewGuid())], media: [new("FILE", ObjectKey: "replacement/file")]);
        var response = original is null
            ? await client.PostAsJsonAsync(host.Articles, request)
            : await client.PutAsJsonAsync($"{host.Articles}/{original.ArticleId}", new ArticleUpdateRequest(original.Version, request));
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        await using var db = host.NewDb();
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        if (original is null)
        {
            Assert.Empty(await db.Articles.ToListAsync());
            Assert.Empty(await db.ArticleAudiences.ToListAsync());
            Assert.Empty(await db.ArticleMedia.ToListAsync());
        }
        else
        {
            var stored = await db.Articles.Include(a => a.Audiences).Include(a => a.Media).SingleAsync();
            Assert.Equal(original.Version, stored.Version);
            Assert.Equal(host.Account, Assert.Single(stored.Audiences).AudienceId);
            Assert.Equal("original/file", Assert.Single(stored.Media).ObjectKey);
        }
    }

    [Fact]
    public async Task AudienceChangeRevalidatesAndNonTargetedConversionDeletesChildRows()
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var article = await Create(client, host);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync($"{host.Articles}/{article.ArticleId}",
            new ArticleUpdateRequest(article.Version, Write("TARGETED")))).StatusCode);
        article = await Read<ArticleResponse>(await client.PutAsJsonAsync($"{host.Articles}/{article.ArticleId}",
            new ArticleUpdateRequest(article.Version, Write("TARGETED", [new("ACCOUNT", host.Account)]))));
        article = await Read<ArticleResponse>(await client.PutAsJsonAsync($"{host.Articles}/{article.ArticleId}",
            new ArticleUpdateRequest(article.Version, Write("MEMBERS_ONLY"))));
        Assert.Empty(article.Audiences);
        await using var db = host.NewDb();
        Assert.Empty(await db.ArticleAudiences.ToListAsync());
    }

    [Fact]
    public async Task UnconfiguredProductionBoundaryReturns503WithoutFakeSuccess()
    {
        await using var host = new ContentTestHost(useMembershipFake: false);
        using var client = await host.InitializeAsync();
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync(host.Articles,
            Write("TARGETED", [new("ACCOUNT", host.Account)]))).StatusCode);
        var members = await Publish(client, host, await Create(client, host, Write("MEMBERS_ONLY")));
        // A verified AA has no Company context: known non-member, so hidden resource rather than dependency outage.
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{host.Feed}/{members.ArticleId}")).StatusCode);
        var publicArticle = await Publish(client, host, await Create(client, host));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"{host.Feed}/{publicArticle.ArticleId}")).StatusCode);
    }
}
