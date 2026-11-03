using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishInvoiceOutbox;
public sealed record PublishInvoiceOutboxCommand : IRequest<int>;
