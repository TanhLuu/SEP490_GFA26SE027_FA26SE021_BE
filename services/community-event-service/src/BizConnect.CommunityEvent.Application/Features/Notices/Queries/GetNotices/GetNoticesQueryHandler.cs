using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotices;
public sealed class GetNoticesQueryHandler(INoticeStore notices, ICommunityAccessAuthorizer access, TimeProvider clock)
    : IRequestHandler<GetNoticesQuery, PageResult<NoticeView>>
{
    public async Task<PageResult<NoticeView>> Handle(GetNoticesQuery query, CancellationToken ct)
    {
        access.EnsureTenantPermission(query.TenantId, CommunityPermissions.CONTENT_MANAGE);
        var page = await notices.ListAsync(query.TenantId, new PageRequest(query.Page, query.PageSize), ct);
        var reads = await notices.ReadCountsAsync(query.TenantId, page.Items.Select(x => x.NoticeId).ToArray(), ct);
        var now = clock.GetUtcNow();
        return new(page.Items.Select(x =>
        {
            var read = reads.GetValueOrDefault(x.NoticeId);
            return NoticeMessages.View(x, read, x.RecipientCount - read, now);
        }).ToArray(), page.TotalCount, page.Page, page.PageSize);
    }
}
