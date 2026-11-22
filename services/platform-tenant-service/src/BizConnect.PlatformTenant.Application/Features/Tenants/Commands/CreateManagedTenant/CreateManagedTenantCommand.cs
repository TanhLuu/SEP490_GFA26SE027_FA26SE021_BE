using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.Tenants.Commands.CreateManagedTenant;
public sealed record CreateManagedTenantCommand(CreateManagedTenantRequest Request) : IRequest<ManagedTenantCreated>;
