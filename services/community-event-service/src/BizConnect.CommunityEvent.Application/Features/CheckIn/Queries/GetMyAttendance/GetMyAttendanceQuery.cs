using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetMyAttendance;
public sealed record GetMyAttendanceQuery(Guid Tenant, Guid EventId) : IQuery<AttendanceDto?>, IOwnRegistrationRead;
