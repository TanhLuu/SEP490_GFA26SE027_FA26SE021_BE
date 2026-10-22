using BizConnect.CompanyMembership.Application.Business;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-reminder-policy"), RequestSizeLimit(4096)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipReminderController(MembershipReminderService service) : ControllerBase
{
    [HttpGet]
    public Task<MembershipReminderView> Get(Guid tenantId, CancellationToken ct) => service.GetAsync(tenantId, ct);
    [HttpPut]
    public Task<MembershipReminderView> Save(Guid tenantId, MembershipReminderInput input, CancellationToken ct) => service.SaveAsync(tenantId, input, ct);
}
