using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Exceptions;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.RecordFailedPayment;
public sealed record RecordFailedPaymentCommand(PlatformSubscriptionPaymentVerified Payment, string Payload, DateTimeOffset ReceivedAt, string Error) : IRequest;
