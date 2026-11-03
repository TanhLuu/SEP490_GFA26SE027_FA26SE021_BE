using MediatR;
using BizConnect.B2BNetworking.Application.Abstractions.Messaging;

namespace BizConnect.B2BNetworking.Application.Features.Meetings.Queries.GetMeeting;

public sealed record GetMeetingQuery(Guid CompanyId, Guid MeetingId) : IQuery<MeetingDetailView>;
