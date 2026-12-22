using BizConnect.CommunityEvent.Application.Features.AssociationObligations;
using BizConnect.CommunityEvent.Application.Features.AssociationObligations.Commands.CancelEventForAssociation;
using BizConnect.CommunityEvent.Application.Features.AssociationObligations.Commands.RecordRefundForAssociation;
using BizConnect.CommunityEvent.Application.Features.AssociationObligations.Queries.GetAssociationObligations;
using BizConnect.CommunityEvent.Application.Features.AssociationObligations.Queries.ListEventObligations;
using BizConnect.CommunityEvent.Application.Features.Events;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BizConnect.CommunityEvent.API.Controllers;
/// <summary>Super Admin: settles the paid events of a suspended association in its place. Only their fees are shown, never its content.</summary>
[ApiController, Route("api/admin/tenants/{tenantId:guid}/event-obligations")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AssociationObligationsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<EventObligation>> List(Guid tenantId, CancellationToken ct) => sender.Send(new ListEventObligationsQuery(tenantId), ct);

    [HttpPost("{eventId:guid}/cancel")]
    public Task<EventDto> Cancel(Guid tenantId, Guid eventId, CancelEventForAssociationRequest request, CancellationToken ct) =>
        sender.Send(new CancelEventForAssociationCommand(tenantId, eventId, request), ct);

    /// <summary>The fee was transferred back outside BizConnect; this only records it.</summary>
    [HttpPost("{eventId:guid}/registrations/{registrationId:guid}/refund")]
    public Task<EventFeePayment> RecordRefund(Guid tenantId, Guid eventId, Guid registrationId, RecordRefundForAssociationRequest request, CancellationToken ct) =>
        sender.Send(new RecordRefundForAssociationCommand(tenantId, eventId, registrationId, request), ct);
}

/// <summary>Read by Platform with its machine credential; the Gateway blocks /api/internal.</summary>
[ApiController, Route("api/internal/tenant-lifecycle/{tenantId:guid}")]
[Authorize(AuthenticationSchemes = PlatformReadScheme)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InternalTenantLifecycleController(ISender sender) : ControllerBase
{
    public const string PlatformReadScheme = "PlatformTenantLifecycleRead";
    public const string PlatformReadScope = "community.tenant-lifecycle.read";

    [HttpGet]
    public async Task<ActionResult<AssociationObligations>> Get(Guid tenantId, CancellationToken ct)
    {
        // The signed tenant of the platform token must be the association being read.
        if (tenantId == Guid.Empty || User.FindFirst("platform.tenant")?.Value != tenantId.ToString("D"))
            return Forbid(PlatformReadScheme);
        return await sender.Send(new GetAssociationObligationsQuery(tenantId), ct);
    }
}
