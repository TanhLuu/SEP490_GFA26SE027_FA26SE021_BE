using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Features.MembershipReminders;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave;
using BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet;
using MediatR;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-reminder-policy"), RequestSizeLimit(4096)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipReminderController(MediatR.ISender service) : ControllerBase
{
    [HttpGet]
    public Task<MembershipReminderView> Get(Guid tenantId, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipReminders.Queries.ReminderGet.ReminderGetQuery(tenantId), ct);
    [HttpPut]
    public Task<MembershipReminderView> Save(Guid tenantId, MembershipReminderInput input, CancellationToken ct) => service.Send(new BizConnect.CompanyMembership.Application.Features.MembershipReminders.Commands.ReminderSave.ReminderSaveCommand(tenantId, input), ct);
}
