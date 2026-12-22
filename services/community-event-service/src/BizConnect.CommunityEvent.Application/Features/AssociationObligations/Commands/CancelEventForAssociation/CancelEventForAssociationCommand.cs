using BizConnect.CommunityEvent.Application.Abstractions.Messaging;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Exceptions;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BizConnect.CommunityEvent.Application.Features.AssociationObligations.Commands.CancelEventForAssociation;
/// <summary>The Super Admin cancels a paid event of a suspended association that does not settle it. It never confirms that one took place.</summary>
public sealed record CancelEventForAssociationCommand(Guid TenantId, Guid EventId, CancelEventForAssociationRequest Request) : ICommand<EventDto>;

public sealed class CancelEventForAssociationCommandHandler(IEventStore events, IEventRegistrationStore registrations, IEventMutationStore mutations, IOutboxStore outbox,
    ICommunityMaintenanceRunner runner, ICurrentActor actor, ICommunityPackagePolicy tenants, TimeProvider clock, ILogger<CancelEventForAssociationCommandHandler> logger)
    : IRequestHandler<CancelEventForAssociationCommand, EventDto>
{
    public async Task<EventDto> Handle(CancelEventForAssociationCommand command, CancellationToken ct)
    {
        await AssociationObligationRules.RequirePlatformAsync(actor, tenants, command.TenantId, ct);
        var reason = AssociationObligationRules.Reason(command.Request.Reason);
        var e = await events.FindAsync(command.TenantId, command.EventId, ct) ?? throw new NotFoundException();
        // Free events owe nothing to anyone and stay the association's own decision.
        if (!e.PaymentRequired)
            throw new EventStateException("The event is free.", "EVENT_WITHOUT_OBLIGATION");
        return await new EventCancellation(events, registrations, clock, mutations, outbox, runner, logger)
            .CancelAsync(command.TenantId, command.EventId, new(command.Request.Version, $"Quản trị viên nền tảng hủy thay hiệp hội. {reason}"), ct);
    }
}
