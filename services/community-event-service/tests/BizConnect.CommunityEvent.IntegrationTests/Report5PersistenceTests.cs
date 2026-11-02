using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;
public sealed class Report5PersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private static Article Article() => ArticleRules.Create(Guid.NewGuid(), Guid.NewGuid(), "Tin kiểm thử", null, "Nội dung kiểm thử", ContentVisibility.MEMBERS_ONLY, [], DateTimeOffset.UtcNow);
    [Fact(DisplayName = "IT-COMMUNITY-001: Persisted article version rejects a second stale editor")]
    public async Task Concurrent_editor_cannot_overwrite_new_content()
    {
        await using var db = fixture.Open();
        var article = Article();
        db.Add(article);
        await db.SaveChangesAsync();
        await using var stale = fixture.Open();
        var copy = await stale.Articles.SingleAsync(x => x.ArticleId == article.ArticleId);
        ArticleRules.Update(article, "Bản mới", null, "Nội dung mới", ContentVisibility.MEMBERS_ONLY, [], DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
        ArticleRules.Update(copy, "Bản cũ", null, "Ghi đè", ContentVisibility.MEMBERS_ONLY, [], DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => stale.SaveChangesAsync());
        await using var read = fixture.Open();
        Assert.Equal("Bản mới", (await read.Articles.SingleAsync(x => x.ArticleId == article.ArticleId)).Title);
    }

    [Fact(DisplayName = "IT-COMMUNITY-002: Migrated ballot schema stores no voter account company or membership identifier")]
    public async Task Ballot_storage_is_anonymous()
    {
        await using var db = fixture.Open();
        var ballot = db.Model.FindEntityType(typeof(BizConnect.CommunityEvent.Domain.Voting.Ballot))!;
        var name = ballot.GetTableName()!;
        await using var c = new NpgsqlConnection(fixture.ConnectionString);
        await c.OpenAsync();
        await using var cmd = new NpgsqlCommand("SELECT column_name FROM information_schema.columns WHERE table_name=@table", c);
        cmd.Parameters.AddWithValue("table", name);
        await using var reader = await cmd.ExecuteReaderAsync();
        var columns = new List<string>();
        while (await reader.ReadAsync())
            columns.Add(reader.GetString(0));
        Assert.NotEmpty(columns);
        Assert.DoesNotContain(columns, x => x.Contains("account", StringComparison.OrdinalIgnoreCase) || x.Contains("company", StringComparison.OrdinalIgnoreCase) || x.Contains("membership", StringComparison.OrdinalIgnoreCase));
    }

    [Fact(DisplayName = "IT-COMMUNITY-003: Private article management endpoints require authentication")]
    public async Task Api_protects_internal_content()
    {
        await using var api = fixture.Api();
        await api.AssertAnonymousDenied($"/api/tenants/{Guid.NewGuid()}/articles", $"/api/tenants/{Guid.NewGuid()}/voting-sessions");
    }
}
