using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Notices.Queries.GetMyNotice;
public sealed class GetMyNoticeQueryHandler(INoticeRecipientStore recipients, ICurrentActor actor) : IRequestHandler<GetMyNoticeQuery, MemberNoticeView>
{
    public async Task<MemberNoticeView> Handle(GetMyNoticeQuery query, CancellationToken ct) =>
        await recipients.MemberNoticeAsync(query.TenantId, ContentRules.ConsumerAccount(actor), query.NoticeId, ct) ?? throw new NotFoundException();
}
