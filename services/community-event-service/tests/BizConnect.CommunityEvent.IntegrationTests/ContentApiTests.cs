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

}
