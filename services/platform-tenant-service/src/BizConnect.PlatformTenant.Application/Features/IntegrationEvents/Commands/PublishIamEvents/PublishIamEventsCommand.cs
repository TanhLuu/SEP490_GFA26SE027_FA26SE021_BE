using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.IntegrationEvents.Commands.PublishIamEvents;
public sealed record PublishIamEventsCommand : IRequest<OutboxDispatchResult>;
