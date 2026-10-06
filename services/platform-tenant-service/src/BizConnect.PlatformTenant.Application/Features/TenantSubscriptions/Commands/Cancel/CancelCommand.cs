using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Cancel;

public sealed record CancelCommand(
    Guid TenantId,
    Guid SubscriptionId,
    CancelSubscriptionRequest Request) : ICommand<SubscriptionResponse>;
