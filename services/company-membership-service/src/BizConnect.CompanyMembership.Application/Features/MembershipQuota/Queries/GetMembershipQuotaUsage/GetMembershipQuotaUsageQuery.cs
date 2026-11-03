using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota.Queries.GetMembershipQuotaUsage;
public sealed record GetMembershipQuotaUsageQuery(Guid TenantId) : IRequest<MembershipQuotaUsage>;
