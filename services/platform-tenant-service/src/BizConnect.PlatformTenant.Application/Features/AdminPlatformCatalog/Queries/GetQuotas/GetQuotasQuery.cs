using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.PlatformCatalog;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Features.AdminPlatformCatalog.Queries.GetQuotas;

public sealed record GetQuotasQuery() : IQuery<IReadOnlyList<QuotaDefinitionResponse>>;
