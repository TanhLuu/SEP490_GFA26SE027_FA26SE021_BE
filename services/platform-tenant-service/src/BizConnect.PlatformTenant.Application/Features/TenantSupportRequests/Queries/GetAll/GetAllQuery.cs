using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.GetAll;

public sealed record GetAllQuery(
    Guid TenantId) : IQuery<IReadOnlyList<SupportRequestResponse>>;
