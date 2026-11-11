using BizConnect.CommunityEvent.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content.Queries.GetArticle;
using BizConnect.CommunityEvent.Application.Features.Content;

namespace BizConnect.CommunityEvent.UnitTests.Features.Content.Queries;

// FN-044-01 List and view news details
public sealed class GetArticleTests
{
    private readonly ContentStore store = new();
    private readonly TestAccess access = new();

    private Task<ArticleResponse> Read(GetArticleQuery request, CancellationToken ct = default) =>
        new GetArticleQueryHandler(store, access).Handle(request, ct);

}
