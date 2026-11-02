using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishIamOutbox;
public sealed record PublishIamOutboxCommand : IRequest<OutboxDispatchResult>;
