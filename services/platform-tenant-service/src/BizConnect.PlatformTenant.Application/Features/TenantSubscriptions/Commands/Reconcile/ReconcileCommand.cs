using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.TenantWorkspace;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSubscriptions.Commands.Reconcile;
public sealed record ReconcileCommand(Guid TenantId, Guid SubscriptionId) : IRequest<SubscriptionResponse>;
