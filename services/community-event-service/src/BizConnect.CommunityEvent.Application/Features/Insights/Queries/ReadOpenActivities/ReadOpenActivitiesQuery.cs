using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Insights.Queries.ReadOpenActivities;
/// <summary>Events, surveys and votes this member has not joined yet, so a care suggestion can name a real one.</summary>
public sealed record ReadOpenActivitiesQuery(Guid Tenant, Guid Company, Guid MembershipId) : IRequest<OpenActivities>;
