using BizConnect.CommunityEvent.Application.Content.Commands.CreateArticle;
using BizConnect.CommunityEvent.Application.Content.Commands.CreateContentCategory;
using BizConnect.CommunityEvent.Application.Content.Commands.PublishArticle;
using BizConnect.CommunityEvent.Application.Content.Commands.ArchiveArticle;
using BizConnect.CommunityEvent.Application.Content.Queries.GetArticle;
using BizConnect.CommunityEvent.Application.Content.Queries.GetArticles;
using BizConnect.CommunityEvent.Application.Content.Queries.GetAvailableArticle;
using System.Security.Claims;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Integration;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class ContentHandlerTests
{
    private static (HandlerFixture Service, MemoryContent Store, Guid Tenant, Guid Account) Fixture(
        IContentMembershipBoundary? boundary = null)
    {
        var tenant = Guid.NewGuid();
        var account = Guid.NewGuid();
        var actor = new ClaimsCurrentActor(new ClaimsPrincipal(new ClaimsIdentity(
            [new("sub", account.ToString()), new("tenant_id", tenant.ToString()), new("role", "ASSOCIATION_ADMIN")], "test")));
        var store = new MemoryContent();
        return (new HandlerFixture(store, actor, new CommunityAccessAuthorizer(actor),
            new ContentPreparation(store, actor, boundary ?? new UnavailableContentMembershipBoundary())), store, tenant, account);
    }

    [Fact]
    public async Task ApplicationDerivesAuthorFromActorAndCreatesDraft()
    {
        var (service, store, tenant, account) = Fixture();
        var response = await service.Create.Handle(new CreateArticleCommand(tenant, new("Title", "Body", "PUBLIC")), default);
        Assert.Equal(account, response.AuthorAccountId);
        Assert.Equal(tenant, response.TenantId);
        Assert.Equal("DRAFT", response.Status);
        Assert.Equal(1, store.SaveCount);
        Assert.Empty(store.Events);
    }

    [Fact]
    public async Task DuplicateCategoryAndWrongTenantFailBeforeCommit()
    {
        var (service, store, tenant, _) = Fixture();
        store.DuplicateCategory = true;
        await Assert.ThrowsAsync<ConflictException>(() => service.Category.Handle(new CreateContentCategoryCommand(tenant, new("News")), default));
        await Assert.ThrowsAsync<ForbiddenException>(() => service.Category.Handle(new CreateContentCategoryCommand(Guid.NewGuid(), new("News")), default));
        Assert.Equal(0, store.SaveCount);
    }

    [Fact]
    public async Task EachLifecycleMutationAppendsOneBoundedEventAndStaleRetryAppendsNone()
    {
        var (service, store, tenant, _) = Fixture();
        var draft = await service.Create.Handle(new CreateArticleCommand(tenant, new("Title", "secret-body-not-in-event", "PUBLIC")), default);
        var published = await service.Publish.Handle(new PublishArticleCommand(tenant, draft.ArticleId, draft.Version), default);
        Assert.Single(store.Events);
        await Assert.ThrowsAsync<ContentStateException>(() => service.Publish.Handle(new PublishArticleCommand(tenant, draft.ArticleId, draft.Version), default));
        await Assert.ThrowsAsync<ContentStateException>(() => service.Publish.Handle(new PublishArticleCommand(tenant, draft.ArticleId, published.Version), default));
        Assert.Single(store.Events);
        await service.Archive.Handle(new ArchiveArticleCommand(tenant, draft.ArticleId, published.Version), default);
        Assert.Equal(2, store.Events.Count);
        Assert.Equal(3, store.SaveCount);
        Assert.All(store.Events, e => Assert.DoesNotContain("secret-body-not-in-event", e.Payload));
    }

    [Fact]
    public async Task UnavailableAudienceVerificationDoesNotAppendOrSave()
    {
        var (service, store, tenant, account) = Fixture();
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() =>
            service.Create.Handle(new CreateArticleCommand(tenant, new("Title", "Body", "TARGETED", Audiences: [new("ACCOUNT", account)])), default));
        Assert.Equal(0, store.SaveCount);
        Assert.Empty(store.Events);
        Assert.Null(store.Article);
    }


    private sealed record HandlerFixture(MemoryContent Store, ICurrentActor Actor, ICommunityAccessAuthorizer Access, ContentPreparation Preparation)
    {
        public CreateArticleCommandHandler Create => new(Store, Store, Actor, Access, Preparation, TimeProvider.System);
        public CreateContentCategoryCommandHandler Category => new(Store, Store, Access, TimeProvider.System);
        public PublishArticleCommandHandler Publish => new(Store, Store, Store, Access, Preparation, TimeProvider.System);
        public ArchiveArticleCommandHandler Archive => new(Store, Store, Store, Access, TimeProvider.System);
    }

    [Fact]
    public async Task QueryReadsWithoutSaveOrVersionMutationAndRejectsWrongTenant()
    {
        var (handlers, store, tenant, _) = Fixture();
        var draft = await handlers.Create.Handle(new(tenant, new("Title", "Body", "PUBLIC")), default);
        var handler = new GetArticleQueryHandler(store, handlers.Access);
        var read = await handler.Handle(new(tenant, draft.ArticleId), default);
        Assert.Equal(draft, read);
        var consumer = new GetAvailableArticleQueryHandler(store, handlers.Preparation);
        await Assert.ThrowsAsync<NotFoundException>(() => consumer.Handle(new(tenant, draft.ArticleId), default));
        Assert.Equal(1, store.SaveCount);
        Assert.Empty(store.Events);
        await Assert.ThrowsAsync<ForbiddenException>(() => handler.Handle(new(Guid.NewGuid(), draft.ArticleId), default));
        Assert.Equal(1, store.SaveCount);
        var published = await handlers.Publish.Handle(new(tenant, draft.ArticleId, draft.Version), default);
        Assert.Equal(published, await consumer.Handle(new(tenant, draft.ArticleId), default));
        Assert.Equal(2, store.SaveCount);
        Assert.Single(store.Events);
    }

    [Fact]
    public async Task CreateHandlerForwardsCancellationToRepositoryAndCommit()
    {
        var (handlers, store, tenant, _) = Fixture();
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAsync<ArgumentException>(() => handlers.Create.Handle(
            new(tenant, new("Title", "Body", "PUBLIC", CategoryId: Guid.NewGuid())), cancellation.Token));
        Assert.Equal(cancellation.Token, store.LastToken);
        await handlers.Create.Handle(new(tenant, new("Title", "Body", "PUBLIC")), cancellation.Token);
        Assert.Equal(cancellation.Token, store.LastToken);
    }

    [Fact]
    public async Task QueryUsesBoundedRepositoryPaginationAndDoesNotCommit()
    {
        var (handlers, store, tenant, _) = Fixture();
        using var cancellation = new CancellationTokenSource();
        var result = await new GetArticlesQueryHandler(store, handlers.Access)
            .Handle(new(tenant, new ContentQuery { Page = 2, PageSize = 100 }), cancellation.Token);
        Assert.Equal(100, result.PageSize);
        Assert.Equal(2, result.Page);
        Assert.Equal(cancellation.Token, store.LastToken);
        Assert.Equal(0, store.SaveCount);
        await Assert.ThrowsAsync<ArgumentException>(() => new GetArticlesQueryHandler(store, handlers.Access)
            .Handle(new(tenant, new ContentQuery { PageSize = 101 }), cancellation.Token));
    }

    // Test-only persistence double. Real SQL concurrency/rollback is covered by integration tests.
    private sealed class MemoryContent : IContentRepository, ICommunityUnitOfWork, IOutboxRepository
    {
        public Article? Article { get; private set; }
        public List<OutboxMessage> Events { get; } = [];
        public int SaveCount { get; private set; }
        public CancellationToken LastToken { get; private set; }
        public bool DuplicateCategory { get; set; }
        public void Add(Article article) => Article = article;
        public void Add(ContentCategory category) { }
        public void ExpectVersion(Article article, long version) => article.EnsureVersion(version);
        public Task<Article?> FindArticleAsync(Guid tenantId, Guid articleId, CancellationToken ct) =>
            Task.FromResult(Article?.TenantId == tenantId && Article.ArticleId == articleId ? Article : null);
        public Task<ContentCategory?> FindCategoryAsync(Guid tenantId, Guid categoryId, CancellationToken ct) =>
            Task.FromResult<ContentCategory?>(Remember(ct));
        public Task<bool> CategoryNameExistsAsync(Guid tenantId, string name, Guid? exceptId, CancellationToken ct) =>
            Task.FromResult(DuplicateCategory);
        public Task<PageResult<CategoryResponse>> CategoriesAsync(Guid tenantId, PageRequest page, CancellationToken ct) =>
            throw new NotSupportedException();
        public Task<PageResult<ArticleSummary>> ArticlesAsync(Guid tenantId, ContentQuery filter, PageRequest page,
            ContentReaderContext? reader, CancellationToken ct)
        {
            LastToken = ct;
            return Task.FromResult(new PageResult<ArticleSummary>([], 0, page.Page, page.PageSize));
        }
        private ContentCategory? Remember(CancellationToken ct) { LastToken = ct; return null; }
        public Task<bool> NeedsReaderVerificationAsync(Guid tenantId, Guid accountId, ContentQuery filter, CancellationToken ct) =>
            throw new NotSupportedException();
        public void Append(OutboxMessage message) => Events.Add(message);
        public Task<IReadOnlyList<OutboxMessage>> GetUnpublishedAsync(int limit, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            LastToken = cancellationToken;
            SaveCount++;
            if (Article is not null) typeof(Article).GetProperty(nameof(Article.Version))!.SetValue(Article, Article.Version + 1);
            return Task.FromResult(1);
        }
    }
}
