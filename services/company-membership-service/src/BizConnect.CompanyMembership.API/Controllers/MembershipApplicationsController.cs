using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RequestMoreInformation;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RespondInformationRequest;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RespondRequirement;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.SaveApplicationDocument;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.UpdateApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListApplicationDocuments;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListApplicationRequirements;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListInformationRequests;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/companies/{companyId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipIntakeController(IMediator mediator) : ControllerBase
{
    [HttpGet("associations/{tenantId:guid}/membership-options")]
    public Task<MembershipOptions> Options(Guid companyId, Guid tenantId, CancellationToken ct) => mediator.Send(new GetMembershipOptionsQuery(companyId, tenantId), ct);
    [HttpPost("membership-applications")] public async Task<ActionResult<MembershipApplicationView>> Create(Guid companyId, ApplicationCreateInput input, CancellationToken ct)
    { var view = await mediator.Send(new CreateApplicationCommand(companyId, input), ct); return CreatedAtAction("Get", "MembershipApplications", new { applicationId = view.Application.ApplicationId }, view); }
}
[ApiController, Authorize, Route("api/membership-applications/{applicationId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipApplicationsController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<MembershipApplicationView> Get(Guid applicationId, CancellationToken ct) => mediator.Send(new GetApplicationQuery(applicationId), ct);
    [HttpPut] public Task<MembershipApplicationView> Update(Guid applicationId, ApplicationUpdateInput input, CancellationToken ct) => mediator.Send(new UpdateApplicationCommand(applicationId, input), ct);
    [HttpPost("submit")] public Task<MembershipApplicationView> Submit(Guid applicationId, VersionCommand input, CancellationToken ct) => mediator.Send(new SubmitApplicationCommand(applicationId, input, false), ct);
    [HttpPost("resubmit")] public Task<MembershipApplicationView> Resubmit(Guid applicationId, VersionCommand input, CancellationToken ct) => mediator.Send(new SubmitApplicationCommand(applicationId, input, true), ct);
    [HttpGet("requirements")] public Task<IReadOnlyList<MembershipApplicationRequirement>> Requirements(Guid applicationId, CancellationToken ct) => mediator.Send(new ListApplicationRequirementsQuery(applicationId), ct);
    [HttpPut("requirements/{applicationRequirementId:guid}/response")] public Task<MembershipApplicationRequirement> RespondRequirement(Guid applicationId, Guid applicationRequirementId, InformationResponseInput input, CancellationToken ct)
        => mediator.Send(new RespondRequirementCommand(applicationId, applicationRequirementId, input), ct);
    [HttpGet("documents")] public Task<IReadOnlyList<MembershipApplicationDocument>> Documents(Guid applicationId, CancellationToken ct) => mediator.Send(new ListApplicationDocumentsQuery(applicationId), ct);
    [HttpPost("documents")] public async Task<ActionResult<MembershipApplicationDocument>> AddDocument(Guid applicationId, ApplicationDocumentInput input, CancellationToken ct)
    { var document = await mediator.Send(new SaveApplicationDocumentCommand(applicationId, null, input), ct); return CreatedAtAction(nameof(Documents), new { applicationId }, document); }
    [HttpPut("documents/{documentId:guid}")] public Task<MembershipApplicationDocument> UpdateDocument(Guid applicationId, Guid documentId, ApplicationDocumentInput input, CancellationToken ct)
        => mediator.Send(new SaveApplicationDocumentCommand(applicationId, documentId, input), ct);
    [HttpGet("information-requests")] public Task<IReadOnlyList<MembershipInformationRequest>> Requests(Guid applicationId, CancellationToken ct) => mediator.Send(new ListInformationRequestsQuery(applicationId), ct);
    [HttpPost("information-requests/{requestId:guid}/respond")] public Task<MembershipInformationRequest> RespondRequest(Guid applicationId, Guid requestId, InformationRequestResponseInput input, CancellationToken ct)
        => mediator.Send(new RespondInformationRequestCommand(applicationId, requestId, input), ct);
}
[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-applications"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMembershipApplicationsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{applicationId:guid}/approve")] public Task<MembershipApprovalResult> Approve(Guid tenantId, Guid applicationId, MembershipApprovalInput input, CancellationToken ct)
        => mediator.Send(new ApproveApplicationCommand(tenantId, applicationId, input), ct);
    [HttpGet] public Task<MembershipPage<MembershipApplication>> List(Guid tenantId, CancellationToken ct,
        [FromQuery] MembershipApplicationStatus? status = null, [FromQuery] Guid? companyId = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListTenantApplicationsQuery(tenantId, status, companyId, search, page, pageSize), ct);
    [HttpGet("{applicationId:guid}")] public Task<MembershipApplicationView> Get(Guid tenantId, Guid applicationId, CancellationToken ct) => mediator.Send(new GetTenantApplicationQuery(tenantId, applicationId), ct);
    [HttpPost("{applicationId:guid}/request-more-info")] public Task<MembershipInformationRequest> MoreInfo(Guid tenantId, Guid applicationId, MoreInformationInput input, CancellationToken ct) => mediator.Send(new RequestMoreInformationCommand(tenantId, applicationId, input), ct);
    [HttpPost("{applicationId:guid}/reject")] public Task<MembershipApplicationView> Reject(Guid tenantId, Guid applicationId, ApplicationRejectionInput input, CancellationToken ct) => mediator.Send(new RejectApplicationCommand(tenantId, applicationId, input), ct);
}
