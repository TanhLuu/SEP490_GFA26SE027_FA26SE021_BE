using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipIntakeController(MembershipCatalogService catalog, MembershipApplicationService applications) : ControllerBase
{
    [HttpGet("associations/{tenantId:guid}/membership-options")]
    public Task<MembershipOptions> Options(Guid companyId, Guid tenantId, CancellationToken ct) => catalog.OptionsAsync(companyId, tenantId, ct);
    [HttpPost("membership-applications")] public async Task<ActionResult<MembershipApplicationView>> Create(Guid companyId, ApplicationCreateInput input, CancellationToken ct)
    { var view = await applications.CreateAsync(companyId, input, ct); return CreatedAtAction("Get", "MembershipApplications", new { applicationId = view.Application.ApplicationId }, view); }
}
[ApiController, Authorize, Route("api/membership-applications/{applicationId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipApplicationsController(MembershipApplicationService service) : ControllerBase
{
    [HttpGet] public Task<MembershipApplicationView> Get(Guid applicationId, CancellationToken ct) => service.GetAsync(applicationId, ct);
    [HttpPut] public Task<MembershipApplicationView> Update(Guid applicationId, ApplicationUpdateInput input, CancellationToken ct) => service.UpdateAsync(applicationId, input, ct);
    [HttpPost("submit")] public Task<MembershipApplicationView> Submit(Guid applicationId, VersionCommand input, CancellationToken ct) => service.SubmitAsync(applicationId, input, false, ct);
    [HttpPost("resubmit")] public Task<MembershipApplicationView> Resubmit(Guid applicationId, VersionCommand input, CancellationToken ct) => service.SubmitAsync(applicationId, input, true, ct);
    [HttpGet("requirements")] public Task<IReadOnlyList<MembershipApplicationRequirement>> Requirements(Guid applicationId, CancellationToken ct) => service.RequirementsAsync(applicationId, ct);
    [HttpPut("requirements/{applicationRequirementId:guid}/response")] public Task<MembershipApplicationRequirement> RespondRequirement(Guid applicationId, Guid applicationRequirementId, InformationResponseInput input, CancellationToken ct)
        => service.RespondRequirementAsync(applicationId, applicationRequirementId, input, ct);
    [HttpGet("documents")] public Task<IReadOnlyList<MembershipApplicationDocument>> Documents(Guid applicationId, CancellationToken ct) => service.DocumentsAsync(applicationId, ct);
    [HttpPost("documents")] public async Task<ActionResult<MembershipApplicationDocument>> AddDocument(Guid applicationId, ApplicationDocumentInput input, CancellationToken ct)
    { var document = await service.WriteDocumentAsync(applicationId, null, input, ct); return CreatedAtAction(nameof(Documents), new { applicationId }, document); }
    [HttpPut("documents/{documentId:guid}")] public Task<MembershipApplicationDocument> UpdateDocument(Guid applicationId, Guid documentId, ApplicationDocumentInput input, CancellationToken ct)
        => service.WriteDocumentAsync(applicationId, documentId, input, ct);
    [HttpGet("information-requests")] public Task<IReadOnlyList<MembershipInformationRequest>> Requests(Guid applicationId, CancellationToken ct) => service.RequestsAsync(applicationId, ct);
    [HttpPost("information-requests/{requestId:guid}/respond")] public Task<MembershipInformationRequest> RespondRequest(Guid applicationId, Guid requestId, InformationRequestResponseInput input, CancellationToken ct)
        => service.RespondRequestAsync(applicationId, requestId, input, ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-applications"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMembershipApplicationsController(MembershipApplicationService service, MembershipApprovalService approvals) : ControllerBase
{
    [HttpPost("{applicationId:guid}/approve")] public Task<MembershipApprovalResult> Approve(Guid tenantId, Guid applicationId, MembershipApprovalInput input, CancellationToken ct)
        => approvals.ApproveAsync(tenantId, applicationId, input, ct);
    [HttpGet] public Task<MembershipPage<MembershipApplication>> List(Guid tenantId, CancellationToken ct,
        [FromQuery] MembershipApplicationStatus? status = null, [FromQuery] Guid? companyId = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => service.ListAsync(tenantId, status, companyId, search, page, pageSize, ct);
    [HttpGet("{applicationId:guid}")] public Task<MembershipApplicationView> Get(Guid tenantId, Guid applicationId, CancellationToken ct) => service.ReviewAsync(tenantId, applicationId, ct);
    [HttpPost("{applicationId:guid}/request-more-info")] public Task<MembershipInformationRequest> MoreInfo(Guid tenantId, Guid applicationId, MoreInformationInput input, CancellationToken ct) => service.MoreInfoAsync(tenantId, applicationId, input, ct);
    [HttpPost("{applicationId:guid}/reject")] public Task<MembershipApplicationView> Reject(Guid tenantId, Guid applicationId, ApplicationRejectionInput input, CancellationToken ct) => service.RejectAsync(tenantId, applicationId, input, ct);
}
