using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
public sealed record ReadEngagementSignalsQuery(Guid Tenant, Guid Company, DateTimeOffset Start, DateTimeOffset End, int ExpiringWithinDays = 30) : IRequest<EngagementSignals>;
