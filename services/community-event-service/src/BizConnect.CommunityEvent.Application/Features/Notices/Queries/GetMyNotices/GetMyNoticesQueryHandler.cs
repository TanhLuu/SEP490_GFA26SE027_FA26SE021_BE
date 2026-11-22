using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotices;
public sealed class GetMyNoticesQueryHandler(INoticeRecipientStore recipients, ICurrentActor actor)
    : IRequestHandler<GetMyNoticesQuery, PageResult<MemberNoticeView>>
{
    public Task<PageResult<MemberNoticeView>> Handle(GetMyNoticesQuery query, CancellationToken ct)
    {
        if (query.TenantId == Guid.Empty)
            throw new ArgumentException("Association is required.");
        return recipients.MemberNoticesAsync(query.TenantId, ContentRules.ConsumerAccount(actor), new PageRequest(query.Page, query.PageSize), ct);
    }
}
