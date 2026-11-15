using BizConnect.CompanyMembership.Application.Features.Applications.Commands.ApproveApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.WithdrawApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.GetTenantApplication;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Queries.GetMembershipOptions;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Applications;
using BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/companies/{companyId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CompanyMembershipIntakeController(IMediator mediator) : ControllerBase
{
    /// <summary>The company's own join applications (all associations), newest first.</summary>
    [HttpGet("membership-applications")]
    public async Task<MembershipPage<MembershipApplicationSummary>> Applications(Guid companyId, CancellationToken ct, [FromQuery] MembershipApplicationStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        return await mediator.Send(new ListCompanyApplicationsQuery(companyId, status, page, pageSize), ct);
    }

    [HttpGet("association-relationships")]
    public Task<IReadOnlyList<AssociationRelationship>> Relationships(Guid companyId, CancellationToken ct) => mediator.Send(new BizConnect.CompanyMembership.Application.Features.Applications.Queries.ApplicationRelationships.ApplicationRelationshipsQuery(companyId), ct);
    [HttpGet("associations/{tenantId:guid}/membership-options")]
    public Task<MembershipOptions> Options(Guid companyId, Guid tenantId, CancellationToken ct) => mediator.Send(new GetMembershipOptionsQuery(companyId, tenantId), ct);
    [HttpPost("membership-applications")]
    public async Task<ActionResult<MembershipApplicationView>> Create(Guid companyId, ApplicationCreateInput input, CancellationToken ct)
    {
        var view = await mediator.Send(new CreateApplicationCommand(companyId, input), ct);
        return CreatedAtAction("Get", "MembershipApplications", new { applicationId = view.Application.ApplicationId }, view);
    }
}

[ApiController, Authorize, Route("api/membership-applications/{applicationId:guid}"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MembershipApplicationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<MembershipApplicationView> Get(Guid applicationId, CancellationToken ct) => mediator.Send(new GetApplicationQuery(applicationId), ct);
    [HttpPost("submit")]
    public Task<MembershipApplicationView> Submit(Guid applicationId, VersionCommand input, CancellationToken ct) => mediator.Send(new SubmitApplicationCommand(applicationId, input), ct);
    [HttpPost("withdraw")]
    public Task<MembershipApplicationView> Withdraw(Guid applicationId, VersionCommand input, CancellationToken ct) => mediator.Send(new WithdrawApplicationCommand(applicationId, input), ct);
}

[ApiController, Authorize, Route("api/association/tenants/{tenantId:guid}/membership-applications"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationMembershipApplicationsController(IMediator mediator) : ControllerBase
{
    [HttpPost("{applicationId:guid}/approve")]
    public Task<MembershipApprovalResult> Approve(Guid tenantId, Guid applicationId, VersionCommand input, CancellationToken ct) => mediator.Send(new ApproveApplicationCommand(tenantId, applicationId, input), ct);
    [HttpGet]
    public async Task<MembershipPage<MembershipApplicationSummary>> List(Guid tenantId, CancellationToken ct, [FromQuery] MembershipApplicationStatus? status = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => await mediator.Send(new ListTenantApplicationsQuery(tenantId, status, search, page, pageSize), ct);
    [HttpGet("{applicationId:guid}")]
    public Task<MembershipApplicationView> Get(Guid tenantId, Guid applicationId, CancellationToken ct) => mediator.Send(new GetTenantApplicationQuery(tenantId, applicationId), ct);
    [HttpPost("{applicationId:guid}/reject")]
    public Task<MembershipApplicationView> Reject(Guid tenantId, Guid applicationId, ApplicationRejectionInput input, CancellationToken ct) => mediator.Send(new RejectApplicationCommand(tenantId, applicationId, input), ct);
}
