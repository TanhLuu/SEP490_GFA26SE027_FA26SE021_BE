using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Content.Commands.UpdateArticle;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class ArticleMutationTests
{
    [Theory]
    [InlineData("DRAFT")]
    [InlineData("PUBLISHED")]
    public async Task Update_saves_content_and_history_with_the_expected_version(string status)
    {
        var f = new Fixture(status);
        var published = f.Article.PublishedAt;
        var result = await f.Update();
        Assert.Equal("New title", result.Title);
        Assert.Equal(status, result.Status);
        Assert.Equal(published, result.PublishedAt);
        Assert.Equal(4, result.Version);
        Assert.Equal(3, f.ExpectedVersion);
        Assert.Equal("Original", Assert.Single(f.Snapshots).Title);
        Assert.Equal(1, f.Saves);
    }

    [Fact]
    public async Task Delete_draft_commits_only_after_version_validation()
    {
        var f = new Fixture();
        await f.Delete();
        Assert.True(f.Deleted);
        Assert.Equal(3, f.ExpectedVersion);
        Assert.Equal(1, f.Saves);
    }

    [Theory]
    [InlineData("PUBLISHED")]
    [InlineData("ARCHIVED")]
    public async Task Delete_rejects_non_drafts_without_writing(string status)
    {
        var f = new Fixture(status);
        await Assert.ThrowsAsync<ContentStateException>(() => f.Delete());
        Assert.False(f.Deleted);
        Assert.Equal(0, f.Saves);
    }

    [Fact]
    public async Task Update_rejects_archived_content_without_history_or_save()
    {
        var f = new Fixture("ARCHIVED");
        await Assert.ThrowsAsync<ContentStateException>(() => f.Update());
        Assert.Empty(f.Snapshots);
        Assert.Equal(0, f.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stale_versions_do_not_update_or_delete(bool delete)
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ContentStateException>(() => delete ? f.Delete(2) : f.Update(2));
        Assert.Empty(f.Snapshots);
        Assert.False(f.Deleted);
        Assert.Equal(0, f.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Staff_without_manage_permission_cannot_mutate(bool delete)
    {
        var f = new Fixture(role: "CUSTOM");
        await Assert.ThrowsAsync<ForbiddenException>(() => delete ? f.Delete() : f.Update());
        Assert.Equal(0, f.Lookups);
        Assert.Equal(0, f.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Foreign_tenant_authority_is_rejected_before_lookup(bool delete)
    {
        var f = new Fixture(foreignActor: true);
        await Assert.ThrowsAsync<ForbiddenException>(() => delete ? f.Delete() : f.Update());
        Assert.Equal(0, f.Lookups);
        Assert.Equal(0, f.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_article_does_not_mutate(bool delete)
    {
        var f = new Fixture { Missing = true };
        await Assert.ThrowsAsync<NotFoundException>(() => delete ? f.Delete() : f.Update());
        Assert.Empty(f.Snapshots);
        Assert.False(f.Deleted);
        Assert.Equal(0, f.Saves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_persistence_race_cannot_return_success(bool delete)
    {
        var f = new Fixture { SaveFailure = new DbUpdateConcurrencyException("Concurrent mutation") };
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => delete ? f.Delete() : f.Update());
        Assert.Equal(3, f.ExpectedVersion);
        Assert.Equal(0, f.Saves);
    }

    [Fact]
    public async Task Invalid_upload_does_not_capture_history_or_save()
    {
        var f = new Fixture { InvalidFile = true };
        await Assert.ThrowsAsync<ArgumentException>(() => f.Update());
        Assert.Empty(f.Snapshots);
        Assert.Equal(0, f.Saves);
    }

    [Theory]
    [InlineData("DRAFT", "PUBLIC")]
    [InlineData("ARCHIVED", "PUBLIC")]
    [InlineData("PUBLISHED", "MEMBERS_ONLY")]
    public async Task Anonymous_reads_do_not_reveal_unpublished_or_private_content(string status, string visibility)
    {
        var f = new Fixture(status, visibility: visibility);
        await Assert.ThrowsAsync<NotFoundException>(() => f.Workspace.ReadableAsync(f.Article.TenantId, f.Article.ArticleId, false, true, default));
    }

    private sealed class Fixture : IContentRepository, IArticleWorkspaceStore, ICommunityUnitOfWork, IContentMembershipBoundary
    {
        public Article Article { get; }
        public ArticleWorkspaceService Workspace { get; }
        private readonly UpdateArticleCommandHandler handler;
        public List<ArticleResponse> Snapshots { get; } = [];
        public long ExpectedVersion { get; private set; }
        public int Saves { get; private set; }
        public int Lookups { get; private set; }
        public bool Deleted { get; private set; }
        public bool Missing { get; set; }
        public bool InvalidFile { get; set; }
        public Exception? SaveFailure { get; set; }

        public Fixture(string status = "DRAFT", string role = "ASSOCIATION_ADMIN", bool foreignActor = false, string visibility = "PUBLIC")
        {
            var now = DateTimeOffset.UtcNow.AddMinutes(-1);
            Article = Article.Create(Guid.NewGuid(), Guid.NewGuid(), null, "Original", null, "Body", visibility, [], now);
            if (status != "DRAFT") Article.Publish(now);
            if (status == "ARCHIVED") Article.Archive(now);
            SetVersion(3);
            var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("sub", Article.AuthorAccountId.ToString()), new Claim("role", role),
                new Claim("tenant_id", (foreignActor ? Guid.NewGuid() : Article.TenantId).ToString()),
                new Claim("scope_type", "TENANT")], "test")));
            var access = new CommunityAccessAuthorizer(actor);
            var preparation = new ContentPreparation(this, actor, this);
            Workspace = new(this, this, this, access, actor, preparation, TimeProvider.System);
            handler = new(this, this, access, preparation, TimeProvider.System, actor, this);
        }

        private void SetVersion(long value) => typeof(Article).GetProperty(nameof(Article.Version))!.SetValue(Article, value);
        public Task<ArticleResponse> Update(long version = 3) => handler.Handle(new(Article.TenantId, Article.ArticleId, new(version, new("New title", "New body", "PUBLIC"))), default);
        public Task Delete(long version = 3) => Workspace.DeleteAsync(Article.TenantId, Article.ArticleId, version, default);
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            if (SaveFailure is not null) throw SaveFailure;
            SetVersion(Article.Version + 1); Saves++; return Task.FromResult(1);
        }
        public Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct)
        { Lookups++; return Task.FromResult(!Missing && tenantId == Article.TenantId && articleId == Article.ArticleId ? Article : null); }
        public void ExpectVersion(Article article, long version) => ExpectedVersion = version;
        public void Capture(Article article, Guid editor, DateTimeOffset now) => Snapshots.Add(ArticleResponse.From(article));
        public void Delete(Article article) => Deleted = true;
        public Task ValidateFilesAsync(Guid tenant, Guid actor, IReadOnlyList<MediaMetadata> media, IReadOnlyList<string> existing, CancellationToken ct)
        { if (InvalidFile) throw new ArgumentException("Invalid upload"); return Task.CompletedTask; }
        public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => Task.FromResult(true);
        public Task<ContentCategory?> FindCategoryAsync(Guid tenantId, Guid categoryId, CancellationToken ct) => Task.FromResult<ContentCategory?>(null);
        public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> CategoryNameExistsAsync(Guid tenantId, string name, Guid? exceptId, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<CategoryResponse>> CategoriesAsync(Guid tenantId, PageRequest page, CancellationToken ct) => throw new NotSupportedException();
        public void Add(ContentCategory category) => throw new NotSupportedException();
        public void Add(Article article) => throw new NotSupportedException();
        public Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page, ContentReaderContext? reader, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> NeedsReaderVerificationAsync(Guid tenantId, ContentQuery filter, CancellationToken ct) => throw new NotSupportedException();
        public void AddFile(ArticleFile file) => throw new NotSupportedException();
        public Task<int> PendingFilesAsync(Guid tenant, Guid actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<ArticleFileDownload?> FileAsync(Guid tenant, Guid file, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> OwnFileAsync(Guid tenant, Guid file, Guid actor, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<ArticleRevisionSummary>> RevisionsAsync(Guid article, int page, CancellationToken ct) => throw new NotSupportedException();
        public Task<ArticleRevisionView?> RevisionAsync(Guid article, Guid revision, CancellationToken ct) => throw new NotSupportedException();
        public Task RecordReadAsync(Guid article, Guid account, DateTimeOffset now, CancellationToken ct) => throw new NotSupportedException();
        public Task<ArticleStatistics> StatisticsAsync(Guid article, CancellationToken ct) => throw new NotSupportedException();
        public Task<IReadOnlyList<CategoryResponse>> ReaderCategoriesAsync(Guid tenant, ContentReaderContext reader, CancellationToken ct) => throw new NotSupportedException();
    }
}
