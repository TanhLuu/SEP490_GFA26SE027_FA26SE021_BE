using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementMembers;
public sealed record ReadEngagementMembersQuery(Guid? Tenant, Guid? After, int Size) : IRequest<EngagementMemberPage>;
