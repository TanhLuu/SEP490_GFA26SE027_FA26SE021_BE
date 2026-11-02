using MediatR;
using BizConnect.PlatformTenant.Application.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.OutboxDelivery.Commands.PublishSupportNotice;
public sealed record PublishSupportNoticeCommand : IRequest<bool>;
