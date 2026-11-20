using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetAiTenantUsage;
public sealed record GetAiTenantUsageQuery(int Page, int PageSize, string? Search, string Correlation) : IQuery<AiTenantUsagePage>;
