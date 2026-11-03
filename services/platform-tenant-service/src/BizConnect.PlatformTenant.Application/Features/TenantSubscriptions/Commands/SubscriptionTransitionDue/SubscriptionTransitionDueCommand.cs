using MediatR;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.SubscriptionTransitionDue;
public sealed record SubscriptionTransitionDueCommand(int batchSize) : IRequest<int>;
