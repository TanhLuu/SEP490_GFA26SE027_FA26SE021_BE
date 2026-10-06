using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;

public sealed record ListTenantMembershipsQuery(Guid TenantId, MembershipStatus? Status, Guid? TagId, int PageNumber, int PageSize) : IQuery<MembershipPage<Membership>>;
