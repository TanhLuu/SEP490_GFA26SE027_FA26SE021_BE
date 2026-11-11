using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetDraftArticleFile;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-02 Download attachments and record reads
public sealed class GetDraftArticleFileTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();
    private readonly TestActor actor = new();
    private readonly TestRequests requests = new();

    private Task<ArticleFileDownload> Read(GetDraftArticleFileQuery request, CancellationToken ct = default) =>
        new GetDraftArticleFileQueryHandler(store, access, actor).Handle(request, ct);

    [Fact, UnitCase("FN-044-02", "UTCID02", "N", Pre = "PDF uploaded and attached to the article", Input = "Authorized staff download the draft file",
        Return = "File content returned", Exception = "None")]
    public async Task FN044_02_UTCID02_DownloadsAuthorizedFile()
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
