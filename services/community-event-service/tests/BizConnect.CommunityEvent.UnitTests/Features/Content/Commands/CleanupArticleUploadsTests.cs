using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Commands.CleanupArticleUploads;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Commands;

// FN-043-01 Compose news and attach media
public sealed class CleanupArticleUploadsTests
{
    private readonly ContentStore store = new();
    private readonly TestClock clock = new();

    [Fact, UnitCase("FN-043-01", "UTCID03", "N", Pre = "Valid stored state", Input = "CleanupArticleUploads: deletes Only Expired Unused Files",
        Return = "Deletes Only Expired Unused Files", Exception = "None")]
    public async Task FN043_01_UTCID03_DeletesOnlyExpiredUnusedFiles()
    {
        var expired = new ArticleFile
        {
            FileId = Guid.NewGuid(),
            CreatedAt = TestData.Now.AddDays(-2)
        };
        var retained = new ArticleFile
        {
            FileId = Guid.NewGuid(),
            CreatedAt = expired.CreatedAt,
            Retained = true
        };
        store.Files.Add(expired.FileId, (expired, []));
        store.Files.Add(retained.FileId, (retained, []));

        var result = await new CleanupArticleUploadsCommandHandler(store, clock).Handle(new(), default);

        Assert.Equal(1, result);
        Assert.True(store.Files.ContainsKey(retained.FileId));
    }
}
