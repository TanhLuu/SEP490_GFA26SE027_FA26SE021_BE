using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantStorage.Commands.EnsureStorage;
public sealed record EnsureStorageCommand(Guid TenantId) : IRequest<TenantStorageResponse>;
