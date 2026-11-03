using BizConnect.PlatformTenant.Application.Abstractions.Messaging;

namespace BizConnect.PlatformTenant.Application.Features.AiAdministration.Queries.GetTenantAiUsage;
public sealed record GetTenantAiUsageQuery(Guid TenantId, string Correlation) : IQuery<object>;
