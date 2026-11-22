using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureTenantStorage;
public sealed record EnsureTenantStorageCommand(Guid TenantId) : IRequest<TenantStorageResponse>;
