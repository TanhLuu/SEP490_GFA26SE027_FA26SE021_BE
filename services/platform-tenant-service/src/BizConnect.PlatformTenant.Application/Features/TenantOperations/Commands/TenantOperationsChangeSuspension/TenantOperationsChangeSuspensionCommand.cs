using MediatR;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations.Commands.TenantOperationsChangeSuspension;
public sealed record TenantOperationsChangeSuspensionCommand(Guid tenantId, bool suspend, TenantSuspensionRequest request) : IRequest<TenantLifecycleResponse>;
