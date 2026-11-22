using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetDraftArticleFile;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries.GetDraftArticleFile;

public sealed class GetDraftArticleFileQueryHandlerTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    private Task<ArticleFileDownload> Read(GetDraftArticleFileQuery request, CancellationToken ct = default) =>
        new GetDraftArticleFileQueryHandler(store, access, actor).Handle(request, ct);

    [Fact]
    public async Task DownloadsAuthorizedFile()
    {
        var id = Guid.NewGuid();
        var file = new ArticleFile
        {
            FileId = id,
            TenantId = TestData.Tenant,
            UploadedByAccountId = TestData.Account,
            FileName = "a.pdf",
            ContentType = "application/pdf"
        };

        await store.AddFileAsync(file, "%PDF"u8.ToArray(), default);
        var a = TestData.Article(ArticleStatus.PUBLISHED, media: [new(ArticleMediaType.FILE, "a.pdf", id.ToString("D"))]);
        requests.Returns(a);

        var result = await Read(new(TestData.Tenant, id));

        Assert.Equal("%PDF"u8.ToArray(), result.Content);
    }
}
