using MediatR;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.IssueCheckInToken;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.RevokeCheckInToken;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.QrCheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.ManualCheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Commands.SyncOfflineCheckIn;
using BizConnect.CommunityEvent.Application.CheckIn.Queries.GetMyAttendance;
using BizConnect.CommunityEvent.Application.CheckIn.Queries.GetEventAttendance;
using BizConnect.CommunityEvent.Application.CheckIn.Queries.GetCheckInRegistrations;
using BizConnect.CommunityEvent.Application.CheckIn;
using BizConnect.CommunityEvent.Application.Common;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/events/{eventId:guid}")]
public sealed class CheckInController(ISender sender) : ControllerBase
{
    [HttpPost("registrations/me/checkin-token")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<TokenReceipt> IssueMine(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new IssueCheckInTokenCommand(tenantId, eventId, null), ct);
    [HttpPost("registrations/{registrationId:guid}/checkin-token")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<TokenReceipt> Issue(Guid tenantId, Guid eventId, Guid registrationId, CancellationToken ct) => sender.Send(new IssueCheckInTokenCommand(tenantId, eventId, registrationId), ct);
    [HttpPost("registrations/{registrationId:guid}/checkin-tokens/{tokenId:guid}/revoke")]
    public Task<bool> Revoke(Guid tenantId, Guid eventId, Guid registrationId, Guid tokenId, CancellationToken ct) => sender.Send(new RevokeCheckInTokenCommand(tenantId, eventId, registrationId, tokenId), ct);
    [HttpPost("check-in/qr")]
    public Task<CheckInReceipt> Qr(Guid tenantId, Guid eventId, QrRequest request, CancellationToken ct) => sender.Send(new QrCheckInCommand(tenantId, eventId, request), ct);
    [HttpPost("registrations/{registrationId:guid}/check-in/manual")]
    public Task<CheckInReceipt> Manual(Guid tenantId, Guid eventId, Guid registrationId, CancellationToken ct) => sender.Send(new ManualCheckInCommand(tenantId, eventId, registrationId), ct);
    [HttpPost("check-in/offline-sync")]
    public Task<OfflineReceipt> Offline(Guid tenantId, Guid eventId, OfflineRequest request, CancellationToken ct) => sender.Send(new SyncOfflineCheckInCommand(tenantId, eventId, request), ct);
    [HttpGet("attendance")]
    public Task<PageResult<AttendanceDto>> List(Guid tenantId, Guid eventId, CancellationToken ct, int page = 1, int pageSize = 20, string? method = null) => sender.Send(new GetEventAttendanceQuery(tenantId, eventId, new(page, pageSize), method), ct);
    [HttpGet("registrations/me/attendance")]
    public Task<AttendanceDto?> Mine(Guid tenantId, Guid eventId, CancellationToken ct) => sender.Send(new GetMyAttendanceQuery(tenantId, eventId), ct);
    [HttpGet("attendance/registrations")]
    public Task<PageResult<RegistrationCheckInDto>> Registrations(Guid tenantId, Guid eventId, CancellationToken ct, int page = 1, int pageSize = 20,
        string? status = null, bool? checkedIn = null, Guid? accountId = null, Guid? companyId = null) =>
        sender.Send(new GetCheckInRegistrationsQuery(tenantId, eventId, new(page, pageSize), status, checkedIn, accountId, companyId), ct);
}
