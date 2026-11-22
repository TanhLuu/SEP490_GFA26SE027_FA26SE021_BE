using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetNotice;
public sealed class GetNoticeQueryHandler(INoticeStore notices, ICommunityAccessAuthorizer access, TimeProvider clock)
    : IRequestHandler<GetNoticeQuery, NoticeView>
{
    public async Task<NoticeView> Handle(GetNoticeQuery query, CancellationToken ct)
    {
        access.EnsureTenantPermission(query.TenantId, CommunityPermissions.CONTENT_MANAGE);
        var notice = await notices.FindAsync(query.TenantId, query.NoticeId, ct) ?? throw new NotFoundException();
        var read = (await notices.ReadCountsAsync(query.TenantId, [notice.NoticeId], ct)).GetValueOrDefault(notice.NoticeId);
        return NoticeMessages.View(notice, read, notice.RecipientCount - read, clock.GetUtcNow());
    }
}
