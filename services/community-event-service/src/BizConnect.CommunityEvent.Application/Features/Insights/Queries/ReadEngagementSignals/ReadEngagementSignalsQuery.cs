using BizConnect.CommunityEvent.Application.Features.Insights;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadEngagementSignals;
// Membership and purchased packages are resolved by Insights from Company's scoped private projection first.
public sealed record ReadEngagementSignalsQuery(Guid Tenant, Guid Company, DateTimeOffset Start, DateTimeOffset End, Guid? MembershipId = null, IReadOnlyList<EngagementMembershipPeriod>? MembershipPeriods = null) : IRequest<EngagementSignals>;
