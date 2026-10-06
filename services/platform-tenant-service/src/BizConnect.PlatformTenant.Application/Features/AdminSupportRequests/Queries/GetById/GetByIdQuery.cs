using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Queries.GetById;

public sealed record GetByIdQuery(
    Guid RequestId) : IQuery<SupportRequestResponse>;
