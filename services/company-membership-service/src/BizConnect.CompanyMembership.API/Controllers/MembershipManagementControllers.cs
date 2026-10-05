using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipsController(MembershipLifecycleService service, MembershipMetadataService metadata) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<Membership>> List(Guid companyId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => service.OwnerListAsync(companyId, page, pageSize, ct);
    [HttpGet("{membershipId:guid}")] public Task<Membership> Get(Guid companyId, Guid membershipId, CancellationToken ct) => service.OwnerGetAsync(companyId, membershipId, ct);
    [HttpGet("{membershipId:guid}/contacts")] public Task<IReadOnlyList<MembershipContact>> Contacts(Guid companyId, Guid membershipId, CancellationToken ct) => metadata.OwnerContactsAsync(companyId, membershipId, ct);
}
[ApiController, Authorize, Route("api/companies/{companyId:guid}/memberships/{membershipId:guid}/change-requests"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipChangesController(MembershipLifecycleService service) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipChangeRequest>> List(Guid companyId, Guid membershipId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => service.OwnerChangesAsync(companyId, membershipId, page, pageSize, ct);
    [HttpGet("{requestId:guid}")] public Task<MembershipChangeRequest> Get(Guid companyId, Guid membershipId, Guid requestId, CancellationToken ct) => service.ChangeAsync(companyId, membershipId, requestId, true, ct);
    [HttpPost] public async Task<ActionResult<MembershipChangeRequest>> Create(Guid companyId, Guid membershipId, ChangeRequestInput input, CancellationToken ct)
    { var row = await service.CreateChangeAsync(companyId, membershipId, input, ct); return CreatedAtAction(nameof(Get), new { companyId, membershipId, requestId = row.ChangeRequestId }, row); }
    [HttpPost("{requestId:guid}/cancel")] public Task<MembershipChangeRequest> Cancel(Guid companyId, Guid membershipId, Guid requestId, VersionCommand input, CancellationToken ct) => service.CancelChangeAsync(companyId, membershipId, requestId, input, ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/change-requests"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMembershipChangesController(MembershipLifecycleService service) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipChangeRequest>> List(Guid tenantId, Guid membershipId, CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => service.ChangesAsync(tenantId, membershipId, page, pageSize, ct);
    [HttpGet("{requestId:guid}")] public Task<MembershipChangeRequest> Get(Guid tenantId, Guid membershipId, Guid requestId, CancellationToken ct) => service.ChangeAsync(tenantId, membershipId, requestId, false, ct);
    [HttpPost("{requestId:guid}/approve")] public Task<MembershipChangeRequest> Approve(Guid tenantId, Guid membershipId, Guid requestId, MembershipActionInput input, CancellationToken ct) => service.ReviewAsync(tenantId, membershipId, requestId, true, input, ct);
    [HttpPost("{requestId:guid}/reject")] public Task<MembershipChangeRequest> Reject(Guid tenantId, Guid membershipId, Guid requestId, MembershipActionInput input, CancellationToken ct) => service.ReviewAsync(tenantId, membershipId, requestId, false, input, ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/contacts"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipContactsController(MembershipMetadataService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<MembershipContact>> List(Guid tenantId, Guid membershipId, CancellationToken ct) => service.ContactsAsync(tenantId, membershipId, ct);
    [HttpGet("{contactId:guid}")] public async Task<MembershipContact> Get(Guid tenantId, Guid membershipId, Guid contactId, CancellationToken ct) =>
        (await service.ContactsAsync(tenantId, membershipId, ct)).SingleOrDefault(x => x.MembershipContactId == contactId) ?? throw new BusinessException(404, "CONTACT_NOT_FOUND");
    [HttpPost] public async Task<ActionResult<MembershipContact>> Create(Guid tenantId, Guid membershipId, MembershipContactInput input, CancellationToken ct)
    { var row = await service.WriteContactAsync(tenantId, membershipId, null, input, ct); return CreatedAtAction(nameof(Get), new { tenantId, membershipId, contactId = row.MembershipContactId }, row); }
    [HttpPut("{contactId:guid}")] public Task<MembershipContact> Update(Guid tenantId, Guid membershipId, Guid contactId, MembershipContactInput input, CancellationToken ct) => service.WriteContactAsync(tenantId, membershipId, contactId, input, ct);
    [HttpDelete("{contactId:guid}")] public async Task<IActionResult> Delete(Guid tenantId, Guid membershipId, Guid contactId, [FromBody] VersionCommand input, CancellationToken ct)
    { await service.DeleteContactAsync(tenantId, membershipId, contactId, input, ct); return NoContent(); }
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-tags"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipTagsController(MembershipMetadataService service) : ControllerBase
{
    [HttpGet] public Task<MembershipPage<MembershipTag>> List(Guid tenantId, CancellationToken ct, [FromQuery] string? search = null, [FromQuery] ActiveStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => service.TagsAsync(tenantId, search, status, page, pageSize, ct);
    [HttpGet("{tagId:guid}")] public Task<MembershipTag> Get(Guid tenantId, Guid tagId, CancellationToken ct) => service.TagAsync(tenantId, tagId, ct);
    [HttpPost] public async Task<ActionResult<MembershipTag>> Create(Guid tenantId, MembershipTagInput input, CancellationToken ct)
    { var row = await service.WriteTagAsync(tenantId, null, input, ct); return CreatedAtAction(nameof(Get), new { tenantId, tagId = row.MembershipTagId }, row); }
    [HttpPut("{tagId:guid}")] public Task<MembershipTag> Update(Guid tenantId, Guid tagId, MembershipTagInput input, CancellationToken ct) => service.WriteTagAsync(tenantId, tagId, input, ct);
    [HttpPost("{tagId:guid}/activate")] public Task<MembershipTag> Activate(Guid tenantId, Guid tagId, VersionCommand input, CancellationToken ct) => service.TagStateAsync(tenantId, tagId, true, input, ct);
    [HttpPost("{tagId:guid}/deactivate")] public Task<MembershipTag> Deactivate(Guid tenantId, Guid tagId, VersionCommand input, CancellationToken ct) => service.TagStateAsync(tenantId, tagId, false, input, ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/memberships/{membershipId:guid}/tags"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipTagAssignmentsController(MembershipMetadataService service) : ControllerBase
{
    [HttpGet] public Task<IReadOnlyList<MembershipTag>> List(Guid tenantId, Guid membershipId, CancellationToken ct) => service.AssignmentsAsync(tenantId, membershipId, ct);
    [HttpPut("{tagId:guid}")] public async Task<IActionResult> Assign(Guid tenantId, Guid membershipId, Guid tagId, VersionCommand input, CancellationToken ct)
    { await service.AssignAsync(tenantId, membershipId, tagId, true, input, ct); return NoContent(); }
    [HttpDelete("{tagId:guid}")] public async Task<IActionResult> Unassign(Guid tenantId, Guid membershipId, Guid tagId, [FromBody] VersionCommand input, CancellationToken ct)
    { await service.AssignAsync(tenantId, membershipId, tagId, false, input, ct); return NoContent(); }
}
