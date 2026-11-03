using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipAllowances;
public sealed record AllowanceBaselineInput(Guid TenantId, Guid CompanyId, string BenefitCode, string SourceService, IReadOnlyList<string> SourceReferences);
