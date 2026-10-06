using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Support;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminSupportRequests.Queries.GetAll;

public sealed record GetAllQuery() : IQuery<IReadOnlyList<SupportRequestResponse>>;
