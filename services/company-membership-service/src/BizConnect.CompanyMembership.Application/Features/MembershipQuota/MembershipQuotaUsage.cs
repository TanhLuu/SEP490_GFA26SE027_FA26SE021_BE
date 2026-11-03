using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipQuota;
public sealed record MembershipQuotaUsage(Guid TenantId, string Code, long Active, long Reserved, long UsageValue, decimal? LimitValue);
