using System.Text;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.UploadArticleFile;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.UploadArticleFile;

public sealed class UploadArticleFileCommandHandlerTests
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 sample");

    private readonly ContentStore store = new();
    private readonly TestUnit unit = new();
    private readonly TestAccess access = new();
    private readonly TestActor actor = new();

    private Task<ArticleFileView> Upload(string name, string type, byte[] content) =>
        new UploadArticleFileCommandHandler(store, unit, access, new TestClock(), actor).Handle(new(TestData.Tenant, name, type, content), default);

    [Fact]
    public async Task PdfIsStoredAsDraftAttachment()
    {
        var view = await Upload("Kế hoạch.pdf", "application/pdf", Pdf);

        Assert.Equal(("Kế hoạch.pdf", ArticleMediaType.FILE, Pdf.Length), (view.FileName, view.MediaType, view.Size));
        var (file, _) = store.Files[view.FileId];
        Assert.Equal((TestData.Account, false), (file.UploadedByAccountId, file.Retained));
        Assert.Equal(1, unit.Saves);
    }

    [Fact]
    public async Task PathInFileNameIsDropped() =>
        Assert.Equal("report.pdf", (await Upload(@"C:\Users\me\report.pdf", "application/pdf", Pdf)).FileName);

    [Theory]
    [InlineData("report.pdf", "image/png")]
    [InlineData("report.docx", "application/pdf")]
    [InlineData("report.exe", "application/x-msdownload")]
    public async Task DeclaredTypeMustMatchContent(string name, string type)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Upload(name, type, Pdf));
        Assert.Empty(store.Files);
    }

    [Fact]
    public Task FakePdfIsRejected() => Assert.ThrowsAsync<ArgumentException>(() => Upload("report.pdf", "application/pdf", Encoding.ASCII.GetBytes("MZ-binary")));

    [Theory]
    [InlineData(3)]
    [InlineData(10485761)]
    public Task SizeOutsideLimitIsRejected(int size)
    {
        var bytes = new byte[size];
        Pdf.AsSpan(0, Math.Min(size, 4)).CopyTo(bytes);
        return Assert.ThrowsAsync<ArgumentException>(() => Upload("big.pdf", "application/pdf", bytes));
    }

    [Fact]
    public async Task FiftyUnusedUploadsBlockMore()
    {
        for (var i = 0; i < 50; i++)
        {
            var file = new ArticleFile { FileId = Guid.NewGuid(), TenantId = TestData.Tenant, UploadedByAccountId = TestData.Account, FileName = $"f{i}.pdf", ContentType = "application/pdf", CreatedAt = DateTimeOffset.UtcNow };
            store.Files[file.FileId] = (file, Pdf);
        }

        await Assert.ThrowsAsync<ArgumentException>(() => Upload("one-more.pdf", "application/pdf", Pdf));
        Assert.Equal(50, store.Files.Count);
    }

    [Fact]
    public Task MemberWithoutManagePermissionIsRefused()
    {
        access.Failure = new ForbiddenException();
        return Assert.ThrowsAsync<ForbiddenException>(() => Upload("report.pdf", "application/pdf", Pdf));
    }
}
