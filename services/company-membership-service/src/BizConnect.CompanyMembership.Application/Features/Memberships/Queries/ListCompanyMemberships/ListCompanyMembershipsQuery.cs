using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
public sealed record ListCompanyMembershipsQuery(Guid CompanyId, int PageNumber, int PageSize) : IQuery<MembershipPage<MembershipSummary>>;
