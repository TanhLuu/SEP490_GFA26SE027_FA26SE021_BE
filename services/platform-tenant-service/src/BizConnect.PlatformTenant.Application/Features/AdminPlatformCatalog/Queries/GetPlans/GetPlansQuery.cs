using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetPlans;
public sealed record GetPlansQuery(CatalogStatus? Status) : IQuery<IReadOnlyList<PlatformPlanResponse>>;
