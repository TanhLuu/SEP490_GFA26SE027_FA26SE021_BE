using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.TenantSupportRequests.Queries.GetById;

public sealed record GetByIdQuery(
    Guid TenantId,
    Guid RequestId) : IQuery<SupportRequestResponse>;
