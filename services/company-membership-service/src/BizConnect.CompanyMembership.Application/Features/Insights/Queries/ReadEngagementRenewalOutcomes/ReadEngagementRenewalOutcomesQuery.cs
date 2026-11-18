using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementRenewalOutcomes;

public sealed record ReadEngagementRenewalOutcomesQuery(Guid TenantId, DateTimeOffset Since, DateTimeOffset AsOf,
    Guid? After = null, int Size = 200) : IRequest<EngagementRenewalOutcomePage>;
