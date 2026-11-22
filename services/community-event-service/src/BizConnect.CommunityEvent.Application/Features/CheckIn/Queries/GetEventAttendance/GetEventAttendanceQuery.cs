using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetEventAttendance;
public sealed record GetEventAttendanceQuery(Guid Tenant, Guid EventId, PageRequest Page, string? Method) : IQuery<PageResult<AttendanceDto>>;
