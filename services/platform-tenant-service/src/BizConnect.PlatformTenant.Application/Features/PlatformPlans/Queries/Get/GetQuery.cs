using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.PlatformPlans.Queries.Get;

public sealed record GetQuery() : IQuery<IReadOnlyList<PlatformPlanListItemResponse>>;
