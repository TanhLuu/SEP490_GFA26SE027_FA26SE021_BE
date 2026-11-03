using MediatR;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;
public sealed record ProcessVerifiedPaymentCommand(PlatformSubscriptionPaymentVerified Payment, string Payload, DateTimeOffset ReceivedAt) : IRequest<VerifiedPaymentPersistenceResult>;
