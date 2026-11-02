using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Events;
using BizConnect.CommunityEvent.Application.Features.Events.Commands.PromoteEventWaitlist;
using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RecordAttendance;
public sealed class RecordAttendanceCommandHandler(ICheckInStore repository) : IRequestHandler<RecordAttendanceCommand, CheckInReceipt>
{
    public async Task<CheckInReceipt> Handle(RecordAttendanceCommand request, CancellationToken ct)
    {
        var e = request.E;
        var r = request.R;
        var method = request.Method;
        var staff = request.Staff;
        var at = request.At;
        var attendance = AttendanceRules.Create(e, r, at, method, staff);
        var existing = await repository.AttendanceAsync(e.EventId, r.RegistrationId, ct);
        if (existing is not null)
            return new(true, existing.CheckedInAt, true);
        var result = await repository.InsertAttendanceAsync(attendance, ct);
        return new(true, result.Attendance.CheckedInAt, result.Duplicate);
    }
}
