using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetings;

public sealed record GetMeetingsQuery(Guid CompanyId, string? Status = null, DateTimeOffset? From = null,
    DateTimeOffset? To = null, int Page = 1, int PageSize = 20, string? View = null) : IQuery<PagedResult<MeetingView>>;
