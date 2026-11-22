using BizConnect.B2BNetworking.Application.Common;
using MediatR;
using BizConnect.B2BNetworking.Application.Features.Networking;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeeting;

public sealed class GetMeetingQueryHandler(IMeetingStore repository, ICurrentActor actor) : IRequestHandler<GetMeetingQuery, MeetingDetailView>
{
    public async Task<MeetingDetailView> Handle(GetMeetingQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        return await repository.DetailAsync(r.CompanyId, r.MeetingId, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
    }
}
