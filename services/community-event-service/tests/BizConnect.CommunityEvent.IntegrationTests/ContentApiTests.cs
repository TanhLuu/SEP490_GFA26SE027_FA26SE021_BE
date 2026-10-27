using BizConnect.CommunityEvent.Domain;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class ContentApiTests
{
    private static ArticleWriteRequest Write(string visibility = "PUBLIC",
        IReadOnlyList<MediaMetadata>? media = null) =>
        new("Article title", "Private full body", EnumText.Parse<ContentVisibility>(visibility), "Summary only", media);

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
    public async Task News_without_categories_can_be_published_edited_archived_and_restored()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        var draft = await Create(admin, host);
        var published = await Publish(admin, host, draft);
        var edited = await Read<ArticleResponse>(await admin.PutAsJsonAsync($"{host.Articles}/{draft.ArticleId}",
            new ArticleUpdateRequest(published.Version, new("Updated title", "Updated body", ContentVisibility.PUBLIC))));
        Assert.Equal(ArticleStatus.PUBLISHED, edited.Status);
        using var reader = host.Client("BUSINESS_OWNER");
        var detail = await reader.GetAsync($"{host.Feed}/{draft.ArticleId}");
        var json = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.False(json.RootElement.TryGetProperty("category", out _));
        Assert.Equal("Updated title", json.RootElement.GetProperty("title").GetString());
        var feed = JsonDocument.Parse(await reader.GetStringAsync(host.Feed));
        var item = Assert.Single(feed.RootElement.GetProperty("items").EnumerateArray());
        Assert.False(item.TryGetProperty("categoryId", out _));
        Assert.False(item.TryGetProperty("categoryName", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/tenants/{host.Tenant}/content/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync($"{host.Feed}/categories")).StatusCode);
        var archived = await Read<ArticleResponse>(await admin.PostAsJsonAsync($"{host.Articles}/{draft.ArticleId}/archive", new ArticleTransitionRequest(edited.Version)));
        Assert.Equal(HttpStatusCode.NotFound, (await reader.GetAsync($"{host.Feed}/{draft.ArticleId}")).StatusCode);
        var restored = await Read<ArticleResponse>(await admin.PostAsJsonAsync($"{host.Articles}/{draft.ArticleId}/restore", new ArticleTransitionRequest(archived.Version)));
        Assert.Equal(published.PublishedAt, restored.PublishedAt);
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"{host.Feed}/{draft.ArticleId}")).StatusCode);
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
        Assert.Equal(ArticleStatus.DRAFT, article.Status);
        Assert.Null(article.PublishedAt);
        var tenantB = Guid.NewGuid();
        using var other = host.Client(tenant: tenantB);
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync($"{host.Articles}/{article.ArticleId}")).StatusCode);
        var response = await other.GetAsync($"/api/tenants/{tenantB}/articles/{article.ArticleId}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("another tenant", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/tenants/{tenantB}/content/feed/{article.ArticleId}")).StatusCode);
    }

}
