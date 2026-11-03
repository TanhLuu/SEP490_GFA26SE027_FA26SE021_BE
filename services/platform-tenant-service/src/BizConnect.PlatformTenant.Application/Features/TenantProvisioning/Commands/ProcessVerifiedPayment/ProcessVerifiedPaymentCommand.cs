using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment;
public sealed record ProcessVerifiedPaymentCommand(PlatformSubscriptionPaymentVerified Payment, string Payload, DateTimeOffset ReceivedAt) : IRequest<VerifiedPaymentPersistenceResult>;
