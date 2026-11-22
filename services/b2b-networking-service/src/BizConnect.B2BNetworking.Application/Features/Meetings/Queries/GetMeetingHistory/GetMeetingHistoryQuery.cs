using BizConnect.B2BNetworking.Application.Features.Directory;
using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeetingHistory;

public sealed record GetMeetingHistoryQuery(Guid CompanyId, Guid MeetingId, int Page = 1, int PageSize = 20) : IQuery<PagedResult<MeetingHistoryView>>;
