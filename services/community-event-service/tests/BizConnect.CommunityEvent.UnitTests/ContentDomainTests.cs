using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class ContentDomainTests
{
    private static readonly Guid Tenant = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly DateTimeOffset Now = new(2026, 10, 5, 12, 0, 0, TimeSpan.FromHours(7));
    private static Article Draft(string visibility = "PUBLIC", AudienceTarget[]? targets = null, ContentCategory? category = null) =>
        Article.Create(Tenant, Account, category, "Title", "Summary", "Body", visibility, targets ?? [], [], Now);

    [Fact]
    public void CategoryHasCanonicalLifecycleAndTenant()
    {
        var category = ContentCategory.Create(Tenant, "News", null, Now);
        Assert.Equal("ACTIVE", category.Status);
        Assert.Equal(Tenant, category.TenantId);
        Assert.Equal(TimeSpan.Zero, category.CreatedAt.Offset);
        category.Update("Events", "Description");
        Assert.Equal("Events", category.Name);
        category.Deactivate();
        Assert.Equal("INACTIVE", category.Status);
        Assert.Throws<ArgumentException>(() => category.EnsureAssignable(Tenant));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void EmptyCategoryNameIsInvalid(string name) =>
        Assert.Throws<ArgumentException>(() => ContentCategory.Create(Tenant, name, null, Now));

    [Fact]
    public void CrossTenantAndInactiveCategoriesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Draft(category: ContentCategory.Create(Guid.NewGuid(), "Foreign", null, Now)));
        var category = ContentCategory.Create(Tenant, "Local", null, Now);
        category.Deactivate();
        Assert.Throws<ArgumentException>(() => Draft(category: category));
    }

    [Fact]
    public void DraftEditingAndLifecycleRetainHistoricalPublication()
    {
        var article = Draft();
        Assert.Equal("DRAFT", article.Status);
        Assert.Equal(Account, article.AuthorAccountId);
        Assert.Null(article.PublishedAt);
        article.Update(null, "Revised", null, "New body", "PUBLIC", [], [], Now.AddMinutes(1));
        Assert.Equal("Revised", article.Title);
        article.Publish(Now.AddMinutes(2));
        Assert.Equal("PUBLISHED", article.Status);
        Assert.Equal(Now.AddMinutes(2), article.PublishedAt);
        Assert.Equal(TimeSpan.Zero, article.PublishedAt!.Value.Offset);
        Assert.Throws<ContentStateException>(() => article.Publish(Now.AddMinutes(3)));
        Assert.Throws<ContentStateException>(() => article.Update(null, "Edit", null, "Body", "PUBLIC", [], [], Now.AddMinutes(3)));
        article.Archive(Now.AddMinutes(3));
        Assert.Equal("ARCHIVED", article.Status);
        Assert.Equal(Now.AddMinutes(2), article.PublishedAt);
        Assert.Throws<ContentStateException>(() => article.Archive(Now.AddMinutes(4)));
        Assert.Throws<ContentStateException>(() => article.Update(null, "Edit", null, "Body", "PUBLIC", [], [], Now.AddMinutes(4)));
    }

    [Fact]
    public void DraftCannotArchiveOrAcceptAnUnpersistedVersion()
    {
        var article = Draft();
        Assert.Throws<ContentStateException>(() => article.Archive(Now));
        Assert.Throws<ContentStateException>(() => article.EnsureVersion(0));
        Assert.Throws<ContentStateException>(() => article.EnsureVersion(1));
    }

    [Theory]
    [InlineData("", "Body", "PUBLIC")]
    [InlineData("Title", "", "PUBLIC")]
    [InlineData("Title", "Body", "unknown")]
    public void InvalidArticleInputIsRejected(string title, string body, string visibility) =>
        Assert.Throws<ArgumentException>(() => Article.Create(Tenant, Account, null, title, null, body, visibility, [], [], Now));

    [Fact]
    public void TextAndCollectionLimitsAreEnforced()
    {
        Assert.Throws<ArgumentException>(() => ContentCategory.Create(Tenant, new string('x', 151), null, Now));
        Assert.Throws<ArgumentException>(() => Article.Create(Tenant, Account, null, new string('x', 301), null, "Body", "PUBLIC", [], [], Now));
        Assert.Throws<ArgumentException>(() => Draft("TARGETED", Enumerable.Range(0, 201).Select(_ => new AudienceTarget("ACCOUNT", Guid.NewGuid())).ToArray()));
    }

    [Theory]
    [InlineData("PUBLIC")]
    [InlineData("MEMBERS_ONLY")]
    public void NonTargetedArticlesCannotHaveAudience(string visibility)
    {
        Assert.Empty(Draft(visibility).Audiences);
        Assert.Throws<ArgumentException>(() => Draft(visibility, [new("ACCOUNT", Account)]));
    }

    [Fact]
    public void TargetedRequiresUniqueValidAudiences()
    {
        Assert.Throws<ArgumentException>(() => Draft("TARGETED"));
        Assert.Throws<ArgumentException>(() => Draft("TARGETED", [new("ACCOUNT", Account), new("ACCOUNT", Account)]));
        Assert.Throws<ArgumentException>(() => Draft("TARGETED", [new("TENANT", Tenant)]));
        Assert.Throws<ArgumentException>(() => Draft("TARGETED", [new("ACCOUNT", Guid.Empty)]));
    }

    [Theory]
    [InlineData("ACCOUNT")]
    [InlineData("COMPANY")]
    [InlineData("MEMBERSHIP_TIER")]
    [InlineData("ORGANIZATION_UNIT")]
    public void AllCanonicalAudienceTypesAreSupported(string type) =>
        Assert.Equal(type, Assert.Single(Draft("TARGETED", [new(type, Account)]).Audiences).AudienceType);

    [Fact]
    public void SwitchingVisibilityRemovesTargetsAndRetainsUnchangedRowIdentity()
    {
        var article = Draft("TARGETED", [new("ACCOUNT", Account)]);
        var id = Assert.Single(article.Audiences).ArticleAudienceId;
        article.Update(null, "Title", null, "Body", "TARGETED", [new("ACCOUNT", Account)], [], Now);
        Assert.Equal(id, Assert.Single(article.Audiences).ArticleAudienceId);
        article.Update(null, "Title", null, "Body", "PUBLIC", [], [], Now);
        Assert.Empty(article.Audiences);
    }

    [Theory]
    [InlineData("IMAGE")]
    [InlineData("FILE")]
    public void StoredMediaRetainsMetadataAndSortOrder(string type)
    {
        var media = ArticleMedia.Create(Guid.NewGuid(), new(type, "document.pdf", "tenant/object.pdf", SortOrder: 7));
        Assert.Equal(7, media.SortOrder);
        Assert.Equal("tenant/object.pdf", media.ObjectKey);
        Assert.Null(media.ExternalUrl);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("../secret")]
    [InlineData("https://storage/file")]
    [InlineData("data:application/pdf;base64,AAAA")]
    [InlineData("bucket/file?signature=secret")]
    public void InvalidStoredMediaIsRejected(string? key) =>
        Assert.Throws<ArgumentException>(() => ArticleMedia.Create(Guid.NewGuid(), new("FILE", ObjectKey: key)));

    [Theory]
    [InlineData(null)]
    [InlineData("javascript:alert(1)")]
    [InlineData("http://example.com/video")]
    [InlineData("https://user:password@example.com/video")]
    public void InvalidVideoIsRejected(string? url) =>
        Assert.Throws<ArgumentException>(() => ArticleMedia.Create(Guid.NewGuid(), new("VIDEO_LINK", ExternalUrl: url)));

    [Fact]
    public void VideoUsesOnlyHttpsExternalReference()
    {
        Assert.Equal("VIDEO_LINK", ArticleMedia.Create(Guid.NewGuid(), new("VIDEO_LINK", ExternalUrl: "https://example.com/video")).MediaType);
        Assert.Throws<ArgumentException>(() => ArticleMedia.Create(Guid.NewGuid(), new("VIDEO_LINK", ObjectKey: "file", ExternalUrl: "https://example.com/video")));
    }

    [Theory]
    [InlineData("DRAFT", false)]
    [InlineData("PUBLISHED", true)]
    [InlineData("ARCHIVED", false)]
    public void OnlyPublishedContentIsVisible(string status, bool visible)
    {
        var article = Draft();
        if (status != "DRAFT") article.Publish(Now);
        if (status == "ARCHIVED") article.Archive(Now);
        Assert.Equal(visible, ContentReadPolicy.CanRead(article, ContentReaderContext.AccountOnly(Tenant, Account)));
    }

    [Fact]
    public void MembersOnlyNeedsVerifiedActiveMembership()
    {
        var article = Draft("MEMBERS_ONLY");
        article.Publish(Now);
        var reader = ContentReaderContext.AccountOnly(Tenant, Account);
        Assert.False(ContentReadPolicy.CanRead(article, reader));
        Assert.True(ContentReadPolicy.CanRead(article, reader with { ActiveMembership = true }));
        Assert.False(ContentReadPolicy.CanRead(article, reader with { TenantId = Guid.NewGuid(), ActiveMembership = true }));
    }

    [Theory]
    [InlineData("ACCOUNT")]
    [InlineData("COMPANY")]
    [InlineData("MEMBERSHIP_TIER")]
    [InlineData("ORGANIZATION_UNIT")]
    public void TargetedReadRequiresMatchingTrustedContext(string type)
    {
        var target = Guid.NewGuid();
        var article = Draft("TARGETED", [new(type, target)]);
        article.Publish(Now);
        var reader = ContentReaderContext.AccountOnly(Tenant, Account);
        Assert.False(ContentReadPolicy.CanRead(article, reader));
        reader = type switch
        {
            "ACCOUNT" => reader with { AccountId = target },
            "COMPANY" => reader with { CompanyId = target, CompanyUsable = true, ActiveMembership = true },
            "MEMBERSHIP_TIER" => reader with { ActiveMembership = true, MembershipTierIds = [target] },
            _ => reader with { ActiveMembership = true, OrganizationUnitIds = [target] }
        };
        Assert.True(ContentReadPolicy.CanRead(article, reader));
        if (type != "ACCOUNT") Assert.False(ContentReadPolicy.CanRead(article, reader with { ActiveMembership = false }));
    }

    [Fact]
    public void UnknownUnitContextIsUnavailableRatherThanKnownNonmembership()
    {
        var article = Draft("TARGETED", [new("ORGANIZATION_UNIT", Guid.NewGuid())]);
        article.Publish(Now);
        var reader = ContentReaderContext.AccountOnly(Tenant, Account) with { ActiveMembership = true, OrganizationUnitsVerified = false };
        Assert.Throws<ExternalDependencyUnavailableException>(() => ContentReadPolicy.CanRead(article, reader));
        Assert.False(ContentReadPolicy.CanRead(article, reader with { OrganizationUnitsVerified = true }));
    }

    [Fact]
    public async Task MissingProductionConnectorFailsClosed()
    {
        var boundary = new UnavailableContentMembershipBoundary();
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => boundary.ValidateAudienceAsync(Tenant, new("ACCOUNT", Account), default));
        await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(() => boundary.ResolveReaderAsync(Tenant, Account, null, default));
    }
}
