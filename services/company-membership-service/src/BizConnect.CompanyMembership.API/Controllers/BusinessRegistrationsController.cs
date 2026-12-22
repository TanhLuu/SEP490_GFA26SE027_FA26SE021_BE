using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CancelRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Documents;
using BizConnect.CompanyMembership.Application.Features.Registrations;
namespace BizConnect.CompanyMembership.API.Controllers;
[ApiController, Authorize, Route("api/business-registrations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BusinessRegistrationsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<RegistrationView>> Create(RegistrationInput input, CancellationToken ct)
    {
        var view = await mediator.Send(new CreateRegistrationCommand(input), ct);
        return CreatedAtAction(nameof(Get), new { registrationId = view.Registration.RegistrationId }, view);
    }

    // Self-only: lists the authenticated applicant's registrations; no account selector.
    [HttpGet("mine")]
    public Task<MyRegistrationPage> Mine(CancellationToken ct, [FromQuery] BusinessRegistrationStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) => mediator.Send(new ListMyRegistrationsQuery(status, page, pageSize), ct);
    [HttpGet("{registrationId:guid}")]
    public Task<RegistrationView> Get(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationQuery(registrationId, false), ct);
    [HttpPut("{registrationId:guid}")]
    public Task<RegistrationView> Edit(Guid registrationId, RegistrationInput input, CancellationToken ct) => mediator.Send(new EditRegistrationCommand(registrationId, input), ct);
    [HttpPost("{registrationId:guid}/submit")]
    public Task<RegistrationView> Submit(Guid registrationId, VersionCommand input, CancellationToken ct) => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = input.Version }, false, false), ct);
    [HttpPost("{registrationId:guid}/resubmit")]
    public Task<RegistrationView> Resubmit(Guid registrationId, VersionCommand input, CancellationToken ct) => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = input.Version }, false, true), ct);
    // The applicant withdraws a registration that is not approved yet; the tax ID and the account can register again.
    [HttpPost("{registrationId:guid}/cancel")]
    public Task<RegistrationView> Cancel(Guid registrationId, VersionCommand input, CancellationToken ct) => mediator.Send(new CancelRegistrationCommand(registrationId, new ReviewCommand { Version = input.Version }, false), ct);
    [HttpGet("{registrationId:guid}/history")]
    public Task<IReadOnlyList<BusinessRegistrationHistoryView>> History(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationHistoryQuery(registrationId, false), ct);
    [HttpGet("{registrationId:guid}/documents")]
    public Task<IReadOnlyList<RegistrationDocumentView>> Documents(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationDocumentsQuery(registrationId, false), ct);
}

[ApiController, Authorize, Route("api/admin/business-registrations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminBusinessRegistrationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public Task<RegistrationPage> List(CancellationToken ct, [FromQuery] BusinessRegistrationStatus? status = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, [FromQuery] bool reviewOverdue = false) => mediator.Send(new ListRegistrationsQuery(status, search, page, pageSize, reviewOverdue), ct);
    [HttpGet("{registrationId:guid}")]
    public Task<RegistrationView> Get(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationQuery(registrationId, true), ct);
    [HttpGet("{registrationId:guid}/history")]
    public Task<IReadOnlyList<BusinessRegistrationHistoryView>> History(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationHistoryQuery(registrationId, true), ct);
    [HttpGet("{registrationId:guid}/documents")]
    public Task<IReadOnlyList<RegistrationDocumentView>> Documents(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationDocumentsQuery(registrationId, true), ct);
    [HttpPost("{registrationId:guid}/request-more-info")]
    public Task<RegistrationView> MoreInfo(Guid registrationId, ReviewCommand input, CancellationToken ct) => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.NEED_MORE_INFO, input, true, false), ct);
    [HttpPost("{registrationId:guid}/approve")]
    public Task<RegistrationView> Approve(Guid registrationId, VersionCommand input, CancellationToken ct) => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.APPROVED, new ReviewCommand { Version = input.Version }, true, false), ct);
    // Only for a misused identity (for example a tax ID held by someone else); a reason is required.
    [HttpPost("{registrationId:guid}/cancel")]
    public Task<RegistrationView> Cancel(Guid registrationId, ReviewCommand input, CancellationToken ct) => mediator.Send(new CancelRegistrationCommand(registrationId, input, true), ct);
}
