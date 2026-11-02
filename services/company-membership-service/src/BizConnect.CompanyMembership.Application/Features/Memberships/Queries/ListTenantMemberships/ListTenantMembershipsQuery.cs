using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
public sealed record ListTenantMembershipsQuery(Guid TenantId, MembershipStatus? Status, int PageNumber, int PageSize) : IQuery<MembershipPage<Membership>>;
