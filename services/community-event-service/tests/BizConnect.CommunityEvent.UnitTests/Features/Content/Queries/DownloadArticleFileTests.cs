using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.DownloadArticleFile;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-02 Download attachments and record reads
public sealed class DownloadArticleFileTests
{
    private readonly ContentStore store = new();
    private readonly TestRequests requests = new();

    private Task<ArticleFileDownload> Read(DownloadArticleFileQuery request, CancellationToken ct = default) =>
        new DownloadArticleFileQueryHandler(requests, store).Handle(request, ct);

    [Fact, UnitCase("FN-044-02", "UTCID04", "A", Pre = "File attached to article X", Input = "Download that file through a different article",
        Return = "No file returned", Exception = "NotFoundException")]
    public async Task FN044_02_UTCID04_RejectsUnrelatedFile()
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
        requests.Returns(TestData.Article(ArticleStatus.PUBLISHED));

        await Assert.ThrowsAsync<NotFoundException>(() => Read(new(TestData.Tenant, a.ArticleId, id, false, true)));
    }
}
