using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.AddRegistrationDocument;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.CreateRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.EditRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Commands.TransitionRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistration;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationDocuments;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.GetRegistrationHistory;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListRegistrations;
using BizConnect.CompanyMembership.Application.Features.Registrations.Queries.ListMyRegistrations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
namespace BizConnect.CompanyMembership.API.Controllers;

[ApiController, Authorize, Route("api/business-registrations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BusinessRegistrationsController(IMediator mediator) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<RegistrationView>> Create(RegistrationInput input, CancellationToken ct)
    { var view = await mediator.Send(new CreateRegistrationCommand(input), ct); return CreatedAtAction(nameof(Get), new { registrationId = view.Registration.RegistrationId }, view); }
    // Self-only: lists the authenticated applicant's registrations; no account selector.
    [HttpGet("mine")] public Task<MyRegistrationPage> Mine(CancellationToken ct, [FromQuery] BusinessRegistrationStatus? status = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListMyRegistrationsQuery(status, page, pageSize), ct);
    [HttpGet("{registrationId:guid}")] public Task<RegistrationView> Get(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationQuery(registrationId, false), ct);
    [HttpPut("{registrationId:guid}")] public Task<RegistrationView> Edit(Guid registrationId, RegistrationInput input, CancellationToken ct) => mediator.Send(new EditRegistrationCommand(registrationId, input), ct);
    [HttpPost("{registrationId:guid}/submit")] public Task<RegistrationView> Submit(Guid registrationId, VersionCommand input, CancellationToken ct)
        => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = input.Version }, false, false), ct);
    [HttpPost("{registrationId:guid}/resubmit")] public Task<RegistrationView> Resubmit(Guid registrationId, VersionCommand input, CancellationToken ct)
        => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.SUBMITTED, new ReviewCommand { Version = input.Version }, false, true), ct);
    [HttpGet("{registrationId:guid}/history")] public Task<IReadOnlyList<BusinessRegistrationHistory>> History(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationHistoryQuery(registrationId, false), ct);
    [HttpGet("{registrationId:guid}/documents")] public Task<IReadOnlyList<BusinessRegistrationDocument>> Documents(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationDocumentsQuery(registrationId, false), ct);
    [HttpPost("{registrationId:guid}/documents")] public async Task<ActionResult<BusinessRegistrationDocument>> Document(Guid registrationId, DocumentInput input, CancellationToken ct)
    { var document = await mediator.Send(new AddRegistrationDocumentCommand(registrationId, input), ct); return CreatedAtAction(nameof(Documents), new { registrationId }, document); }
}
[ApiController, Authorize, Route("api/admin/business-registrations"), RequestSizeLimit(65536)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminBusinessRegistrationsController(IMediator mediator) : ControllerBase
{
    [HttpGet] public Task<RegistrationPage> List(CancellationToken ct, [FromQuery] BusinessRegistrationStatus? status = null, [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => mediator.Send(new ListRegistrationsQuery(status, search, page, pageSize), ct);
    [HttpGet("{registrationId:guid}")] public Task<RegistrationView> Get(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationQuery(registrationId, true), ct);
    [HttpGet("{registrationId:guid}/history")] public Task<IReadOnlyList<BusinessRegistrationHistory>> History(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationHistoryQuery(registrationId, true), ct);
    [HttpGet("{registrationId:guid}/documents")] public Task<IReadOnlyList<BusinessRegistrationDocument>> Documents(Guid registrationId, CancellationToken ct) => mediator.Send(new GetRegistrationDocumentsQuery(registrationId, true), ct);
    [HttpPost("{registrationId:guid}/start-review")] public Task<RegistrationView> Review(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.UNDER_REVIEW, input, true, false), ct);
    [HttpPost("{registrationId:guid}/request-more-info")] public Task<RegistrationView> MoreInfo(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.NEED_MORE_INFO, input, true, false), ct);
    [HttpPost("{registrationId:guid}/approve")] public Task<RegistrationView> Approve(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.APPROVED, input, true, false), ct);
    [HttpPost("{registrationId:guid}/reject")] public Task<RegistrationView> Reject(Guid registrationId, ReviewCommand input, CancellationToken ct)
        => mediator.Send(new TransitionRegistrationCommand(registrationId, BusinessRegistrationStatus.REJECTED, input, true, false), ct);
}
