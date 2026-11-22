using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetingHistory;

public sealed class GetMeetingHistoryQueryHandler(IMeetingStore repository, ICurrentActor actor) : IRequestHandler<GetMeetingHistoryQuery, PagedResult<MeetingHistoryView>>
{
    public async Task<PagedResult<MeetingHistoryView>> Handle(GetMeetingHistoryQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId); _ = new Pagination(r.Page, r.PageSize).Offset; // reading Offset validates the page
        return await repository.HistoryAsync(r.CompanyId, r.MeetingId, r.Page, r.PageSize, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
    }
}
