using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public sealed record AllowanceConsumeInput(Guid TenantId, Guid CompanyId, string BenefitCode, long Quantity, string IdempotencyKey, string SourceService, string SourceReference, Guid? ConsumptionId = null);
