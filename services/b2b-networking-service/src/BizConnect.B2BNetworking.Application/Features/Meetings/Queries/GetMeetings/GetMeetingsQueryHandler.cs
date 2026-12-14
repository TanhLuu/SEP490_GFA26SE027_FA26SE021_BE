using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetings;

public sealed class GetMeetingsQueryHandler(IMeetingStore repository, ICurrentActor actor) : IRequestHandler<GetMeetingsQuery, PagedResult<MeetingView>>
{
    public Task<PagedResult<MeetingView>> Handle(GetMeetingsQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId); _ = new Pagination(r.Page, r.PageSize);
        if (r.View is not (null or "upcoming" or "history" or "pending" or "overlap") ||
            r.View == "overlap" && (r.From is null || r.To is null || r.From >= r.To) ||
            r.Status is not null && !DomainEnum.TryParse<MeetingStatus>(r.Status, out _) || r.From > r.To)
            throw new RequestFailure(400, "INVALID_MEETING_FILTER");
        return repository.ListAsync(r.CompanyId, r.Status, r.From?.ToUniversalTime(), r.To?.ToUniversalTime(), r.Page, r.PageSize, ct, r.View, actor.AccountId);
    }
}
