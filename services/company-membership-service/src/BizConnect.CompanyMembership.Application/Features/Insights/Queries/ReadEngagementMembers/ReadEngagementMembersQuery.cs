using MediatR;

using BizConnect.CompanyMembership.Application.Features.Insights;
namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementMembers;
public sealed record ReadEngagementMembersQuery(Guid? Tenant, Guid? After, int Size) : IRequest<EngagementMemberPage>;
