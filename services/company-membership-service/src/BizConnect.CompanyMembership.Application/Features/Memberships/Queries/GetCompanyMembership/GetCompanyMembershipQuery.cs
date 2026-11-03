using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
public sealed record GetCompanyMembershipQuery(Guid CompanyId, Guid MembershipId) : IQuery<MembershipSummary>;
