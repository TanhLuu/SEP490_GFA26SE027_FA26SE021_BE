using BizConnect.CommunityEvent.Application.Features.Content.Commands.CleanupArticleUploads;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.UnitTests.Common;
using Xunit;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands.CleanupArticleUploads;

public sealed class CleanupArticleUploadsCommandHandlerTests
{
    private readonly ContentStore store = new();

    private ArticleFile File(TimeSpan age, bool retained = false)
    {
        var file = new ArticleFile { FileId = Guid.NewGuid(), TenantId = TestData.Tenant, UploadedByAccountId = TestData.Account, FileName = "a.pdf", ContentType = "application/pdf", CreatedAt = TestData.Now - age, Retained = retained };
        store.Files[file.FileId] = (file, [1, 2, 3, 4]);
        return file;
    }

    [Fact]
    public async Task OnlyUnusedUploadsOlderThanADayAreRemoved()
    {
        var old = File(TimeSpan.FromHours(25));
        var fresh = File(TimeSpan.FromHours(23));
        var attached = File(TimeSpan.FromDays(3), retained: true);

        var removed = await new CleanupArticleUploadsCommandHandler(store, new TestClock()).Handle(new(), default);

        Assert.Equal(1, removed);
        Assert.False(store.Files.ContainsKey(old.FileId));
        Assert.True(store.Files.ContainsKey(fresh.FileId) && store.Files.ContainsKey(attached.FileId));
    }
}
