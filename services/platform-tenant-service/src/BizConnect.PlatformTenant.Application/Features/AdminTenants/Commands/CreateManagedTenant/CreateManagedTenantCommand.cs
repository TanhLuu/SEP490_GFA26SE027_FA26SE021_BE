using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.IntegrationEvents;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminTenants.Commands.CreateManagedTenant;
public sealed record CreateManagedTenantCommand(CreateManagedTenantRequest Request) : IRequest<ManagedTenantCreated>;
