using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.Tenants;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetTenantProfile;
public sealed record GetTenantProfileQuery(Guid TenantId) : IQuery<TenantProfileResponse>;
