using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Features.PlatformCatalog;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetFeatures;
public sealed record GetFeaturesQuery(CatalogStatus? Status) : IQuery<IReadOnlyList<FeatureDefinitionResponse>>;
