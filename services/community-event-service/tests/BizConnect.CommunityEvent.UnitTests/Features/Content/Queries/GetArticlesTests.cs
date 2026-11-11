using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticles;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-01 List and view news details
public sealed class GetArticlesTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();

}
