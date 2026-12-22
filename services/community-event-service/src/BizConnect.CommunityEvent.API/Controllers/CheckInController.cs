using MediatR;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.RevokeManualCheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.ManualCheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Commands.VenueCheckIn;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetVenueCode;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetMyAttendance;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetEventAttendance;
using BizConnect.CommunityEvent.Application.Features.CheckIn.Queries.GetCheckInRegistrations;
using BizConnect.CommunityEvent.Application.Features.CheckIn;
using BizConnect.CommunityEvent.API.Security;
using BizConnect.CommunityEvent.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
[ApiController]
[Route("api/tenants/{tenantId:guid}/events/{eventId:guid}")]
public sealed class CheckInController(ISender sender) : ControllerBase
{
    /// <summary>Staff display: the rotating venue QR of the event (re-read every window).</summary>
    [HttpGet("check-in/venue-code")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<VenueCodeDto> VenueCode(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new GetVenueCodeQuery(tenantId, eventId), ct);
    /// <summary>The registered participant scans the venue QR: checks in the caller's own registration.</summary>
    [HttpPost("check-in/venue")]
    public Task<CheckInReceipt> Venue(Guid tenantId, Guid eventId, VenueCheckInRequest request, CancellationToken ct) => sender.Send(new VenueCheckInCommand(tenantId, eventId, request), ct);
    [HttpPost("registrations/{registrationId:guid}/check-in/manual"), AllowWhileSuspended]
    public Task<CheckInReceipt> Manual(Guid tenantId, Guid eventId, Guid registrationId, CancellationToken ct) => sender.Send(new ManualCheckInCommand(tenantId, eventId, registrationId), ct);
    [HttpPost("registrations/{registrationId:guid}/check-in/manual/{attendanceId:guid}/revoke"), AllowWhileSuspended]
    public async Task<IActionResult> RevokeManual(Guid tenantId, Guid eventId, Guid registrationId,
        Guid attendanceId, RevokeManualCheckInRequest request, CancellationToken ct)
    {
        await sender.Send(new RevokeManualCheckInCommand(tenantId, eventId, registrationId, attendanceId, request.Reason), ct);
        return NoContent();
    }

    [HttpGet("attendance")]
    public Task<PageResult<AttendanceDto>> List(Guid tenantId, Guid eventId, CancellationToken ct, int page = 1, int pageSize = 20, string? method = null) => sender.Send(new GetEventAttendanceQuery(tenantId, eventId, new(page, pageSize), method), ct);
    [HttpGet("registrations/me/attendance"), AllowOwnRegistrationRead]
    public Task<AttendanceDto?> Mine(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new GetMyAttendanceQuery(tenantId, eventId), ct);
    [HttpGet("attendance/registrations")]
    public async Task<PageResult<RegistrationCheckInDto>> Registrations(Guid tenantId, Guid eventId, CancellationToken ct, int page = 1, int pageSize = 20, string? status = null, bool? checkedIn = null, Guid? accountId = null, Guid? companyId = null)
    {
        return await sender.Send(new GetCheckInRegistrationsQuery(tenantId, eventId, new(page, pageSize), status, checkedIn, accountId, companyId), ct);
    }
}
