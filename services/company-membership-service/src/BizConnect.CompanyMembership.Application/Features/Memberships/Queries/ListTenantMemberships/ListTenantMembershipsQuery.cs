using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
public sealed record ListTenantMembershipsQuery(Guid TenantId, MembershipStatus? Status, int PageNumber, int PageSize, DateTimeOffset? EndsBefore = null, string? Search = null) : IQuery<MembershipPage<MembershipSummary>>;
