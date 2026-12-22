using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.Exceptions;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Application.Features.Maintenance;
using Microsoft.Extensions.Logging;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Events.Commands.CancelEvent;
public sealed class CancelEventCommandHandler(IEventStore repository, IEventRegistrationStore registrationStore, TimeProvider clock, ICommunityAccessAuthorizer authorizer, IEventMutationStore mutations, IOutboxStore outbox, ICommunityMaintenanceRunner runner, ILogger<CancelEventCommandHandler> logger) : IRequestHandler<CancelEventCommand, EventDto>
{
    public Task<EventDto> Handle(CancelEventCommand message, CancellationToken ct)
    {
        EventAccessRules.Manage(authorizer, message.Tenant);
        return new EventCancellation(repository, registrationStore, clock, mutations, outbox, runner, logger).CancelAsync(message.Tenant, message.Id, message.Request, ct);
    }
}
