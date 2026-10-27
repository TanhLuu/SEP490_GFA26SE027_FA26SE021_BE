using MediatR;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Application.Networking;
namespace BizConnect.B2BNetworking.Application.Meetings;

public sealed record GetMeetingQuery(Guid CompanyId, Guid MeetingId) : IRequest<MeetingDetailView>;
public sealed record GetMeetingsQuery(Guid CompanyId, string? Status = null, DateTimeOffset? From = null,
    DateTimeOffset? To = null, int Page = 1, int PageSize = 20) : IRequest<PagedResult<MeetingView>>;
public sealed record GetMeetingHistoryQuery(Guid CompanyId, Guid MeetingId, int Page = 1, int PageSize = 20) : IRequest<PagedResult<MeetingHistoryView>>;
public sealed class GetMeetingHandler(IMeetingRepository repository, ICurrentActor actor) : IRequestHandler<GetMeetingQuery, MeetingDetailView>
{
    public async Task<MeetingDetailView> Handle(GetMeetingQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId);
        return await repository.DetailAsync(r.CompanyId, r.MeetingId, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
    }
}
public sealed class GetMeetingsHandler(IMeetingRepository repository, ICurrentActor actor) : IRequestHandler<GetMeetingsQuery, PagedResult<MeetingView>>
{
    public Task<PagedResult<MeetingView>> Handle(GetMeetingsQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId); _ = new Pagination(r.Page, r.PageSize);
        if (r.Status is not null && !DomainEnum.TryParse<MeetingStatus>(r.Status, out _) || r.From > r.To)
            throw new RequestFailure(400, "INVALID_MEETING_FILTER");
        return repository.ListAsync(r.CompanyId, r.Status, r.From?.ToUniversalTime(), r.To?.ToUniversalTime(), r.Page, r.PageSize, ct);
    }
}
public sealed class GetMeetingHistoryHandler(IMeetingRepository repository, ICurrentActor actor) : IRequestHandler<GetMeetingHistoryQuery, PagedResult<MeetingHistoryView>>
{
    public async Task<PagedResult<MeetingHistoryView>> Handle(GetMeetingHistoryQuery r, CancellationToken ct)
    {
        NetworkingExecution.Owner(actor, r.CompanyId); _ = new Pagination(r.Page, r.PageSize);
        return await repository.HistoryAsync(r.CompanyId, r.MeetingId, r.Page, r.PageSize, ct) ?? throw new RequestFailure(404, "MEETING_NOT_FOUND");
    }
}

