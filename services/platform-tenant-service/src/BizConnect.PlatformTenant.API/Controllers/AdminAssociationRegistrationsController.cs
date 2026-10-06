using MediatR;
using CQRS = BizConnect.PlatformTenant.Application.Features;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Tenants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.PlatformTenant.API.Controllers;

[ApiController]
[Route("api/admin/association-registrations")]
[Authorize(Policy = AuthorizationPolicies.SuperAdminOnly)]
public sealed class AdminAssociationRegistrationsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<AssociationRegistrationListItemResponse>>(
        StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PagedResponse<AssociationRegistrationListItemResponse>>> GetPage(
        [FromQuery] AssociationRegistrationStatus? status,
        [FromQuery] DateTimeOffset? submittedFrom,
        [FromQuery] DateTimeOffset? submittedTo,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        Ok(await mediator.Send(new CQRS.AdminAssociationRegistrations.Queries.GetPage.GetPageQuery(status, submittedFrom, submittedTo, page, pageSize), cancellationToken));

    [HttpGet("{id:guid}")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AssociationRegistrationResponse>> GetById(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminAssociationRegistrations.Queries.GetById.GetByIdQuery(id), cancellationToken));

    [HttpPost("{id:guid}/start-review")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> StartReview(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminAssociationRegistrations.Commands.StartReview.StartReviewCommand(id), cancellationToken));

    [HttpPost("{id:guid}/request-information")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> RequestInformation(
        Guid id,
        RequestRegistrationInformationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminAssociationRegistrations.Commands.RequestInformation.RequestInformationCommand(id, request), cancellationToken));

    [HttpPost("{id:guid}/reject")]
    [ProducesResponseType<AssociationRegistrationResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationResponse>> Reject(
        Guid id,
        RejectAssociationRegistrationRequest request,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminAssociationRegistrations.Commands.Reject.RejectCommand(id, request), cancellationToken));

    [HttpPost("{id:guid}/approve")]
    [ProducesResponseType<AssociationRegistrationApprovalResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AssociationRegistrationApprovalResponse>> Approve(
        Guid id,
        CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new CQRS.AdminAssociationRegistrations.Commands.Approve.ApproveCommand(id), cancellationToken));
}
