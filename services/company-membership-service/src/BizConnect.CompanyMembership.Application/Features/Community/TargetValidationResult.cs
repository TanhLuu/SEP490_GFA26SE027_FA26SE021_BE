using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Community;
public sealed record TargetValidationResult(Guid TenantId, IReadOnlyList<TargetValidation> Targets);
