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

}
