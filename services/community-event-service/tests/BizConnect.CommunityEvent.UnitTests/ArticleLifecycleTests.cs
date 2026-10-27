using BizConnect.CommunityEvent.Domain;
using System.Buffers.Binary;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests;

public sealed class ArticleLifecycleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static Article Draft() => Article.Create(Guid.NewGuid(),Guid.NewGuid(),"Tiêu đề",null,"Nội dung",ContentVisibility.PUBLIC,[],Now);
    [Fact] public void Published_edits_keep_publication_and_require_valid_lifecycle()
    {
        var article=Draft();article.Publish(Now);
        article.Update("Đã sửa",null,"**Nội dung mới**",ContentVisibility.MEMBERS_ONLY,[],Now.AddMinutes(1));article.Presentation("MARKDOWN",null);
        Assert.Equal(ArticleStatus.PUBLISHED,article.Status);Assert.Equal(Now,article.PublishedAt);Assert.Equal("MARKDOWN",article.BodyFormat);
        article.Archive(Now.AddMinutes(2));
        Assert.Throws<ContentStateException>(()=>article.Update("Không sửa",null,"Body",ContentVisibility.PUBLIC,[],Now.AddMinutes(3)));
    }
    [Fact] public void Restore_preserves_first_publication_date()
    {
        var article=Draft();Assert.Throws<ContentStateException>(()=>article.Restore(Now));
        article.Publish(Now);article.Archive(Now.AddMinutes(1));article.Restore(Now.AddMinutes(2));
        Assert.Equal(ArticleStatus.PUBLISHED,article.Status);Assert.Equal(Now,article.PublishedAt);
        Assert.Throws<ContentStateException>(()=>article.Publish(Now.AddMinutes(3)));
    }
    [Fact] public void Cover_requires_an_attached_image_and_html_is_not_a_supported_format()
    {
        var article=Draft();Assert.Equal("TEXT",article.BodyFormat);
        Assert.Throws<ArgumentException>(()=>article.Presentation("HTML",null));
        Assert.Throws<ArgumentException>(()=>article.Presentation("MARKDOWN",Guid.NewGuid().ToString()));
        var file=Guid.NewGuid().ToString();article.Update("Title",null,"Body",ContentVisibility.PUBLIC,[new(ArticleMediaType.IMAGE,"image.png",file)],Now);
        article.Presentation("MARKDOWN",file);Assert.Equal(file,article.CoverObjectKey);
    }
    [Fact] public void Search_filter_has_bounded_input_and_valid_date_range()
    {
        Assert.Throws<ArgumentException>(()=>new ContentQuery{Search=new string('x',201)}.Validate());
        Assert.Throws<ArgumentException>(()=>new ContentQuery{PublishedFrom=Now,PublishedTo=Now.AddDays(-1)}.Validate());
        new ContentQuery{Search="Tin mới"}.Validate();
    }
    [Theory]
    [InlineData("PUBLIC", false, true)]
    [InlineData("MEMBERS_ONLY", false, false)]
    [InlineData("MEMBERS_ONLY", true, true)]
    public void Only_public_or_active_member_articles_are_readable_in_the_same_tenant(string visibility, bool active, bool allowed)
    {
        var tenant = Guid.NewGuid();
        var account = Guid.NewGuid();
        var article = Article.Create(tenant, account, "Title", null, "Body", EnumText.Parse<ContentVisibility>(visibility), [], Now);
        var reader = new ContentReaderContext(tenant, account, Guid.NewGuid(), true, active, []);
        Assert.False(ContentReadPolicy.CanRead(article, reader));
        article.Publish(Now);
        Assert.Equal(allowed, ContentReadPolicy.CanRead(article, reader));
        Assert.False(ContentReadPolicy.CanRead(article, reader with { TenantId = Guid.NewGuid() }));
        Assert.Equal(visibility == "MEMBERS_ONLY", ContentReadPolicy.NeedsVerification(article));
    }
    [Fact]
    public void Removed_targeted_scope_is_rejected_for_writes_and_filters()
    {
        Assert.Throws<ArgumentException>(() => Article.Create(Guid.NewGuid(), Guid.NewGuid(),
            "Title", null, "Body", (ContentVisibility)999, [], Now));
        Assert.Throws<ArgumentException>(() => new ContentQuery { Visibility = "TARGETED" }.Validate());
    }
    [Theory] [InlineData(0,1,false)] [InlineData(1,1,true)] [InlineData(8001,1,false)] [InlineData(8000,8000,false)]
    public void Png_dimensions_are_bounded(int width,int height,bool expected)
    {
        var bytes=new byte[24];"IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(16), (uint)width);BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(20),(uint)height);
        Assert.Equal(expected,ArticleFileValidation.SafeImage(bytes,"image/png"));
    }
    [Fact] public void Fake_office_archive_is_rejected() => Assert.False(ArticleFileValidation.SafeDocument([80,75,3,4],"word/document.xml"));
    [Fact] public void Article_delivery_retry_is_scheduled_and_completion_clears_it()
    {
        var message=BizConnect.CommunityEvent.Domain.Integration.OutboxMessage.CreatePending(new(Guid.NewGuid(),"CommunityArticlePublished",1,"{}",Now));
        for(var i=0;i<12;i++) message.ScheduleRetry("UNAVAILABLE",Now);
        Assert.Equal(OutboxStatus.FAILED,message.Status);Assert.NotNull(message.NextAttemptAt);
        Assert.InRange(message.NextAttemptAt!.Value,Now,Now.AddHours(1));
        message.MarkPublished(Now.AddHours(1));Assert.Null(message.NextAttemptAt);
    }
}
