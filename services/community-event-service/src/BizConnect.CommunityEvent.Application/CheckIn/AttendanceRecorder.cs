using BizConnect.CommunityEvent.Domain.CheckIn;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.CheckIn;

// Shared insertion policy; callers hold the Event root lock for the complete use case.
public sealed class AttendanceRecorder(ICheckInRepository repository)
{
    public async Task<CheckInReceipt> RecordAsync(Event e, EventRegistration r, BizConnect.CommunityEvent.Domain.AttendanceMethod method, Guid? staff, DateTimeOffset at, CancellationToken ct)
    {
        var attendance = Attendance.Create(e, r, at, method, staff);
        var existing = await repository.AttendanceAsync(e.EventId, r.RegistrationId, ct);
        if (existing is not null) return new(true, existing.CheckedInAt, true);
        var result = await repository.InsertAttendanceAsync(attendance, ct);
        return new(true, result.Attendance.CheckedInAt, result.Duplicate);
    }
}
