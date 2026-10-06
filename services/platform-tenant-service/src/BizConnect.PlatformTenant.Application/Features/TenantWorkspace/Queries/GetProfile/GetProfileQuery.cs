using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Tenants;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantWorkspace.Queries.GetProfile;

public sealed record GetProfileQuery(
    Guid TenantId) : IQuery<TenantProfileResponse>;
