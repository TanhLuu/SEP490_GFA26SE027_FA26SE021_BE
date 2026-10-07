using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries;
public sealed record TypedTarget(string Type, Guid Id);
public sealed record TargetValidation(string Type, Guid Id, bool IsValid);
public sealed record TargetValidationResult(Guid TenantId, IReadOnlyList<TargetValidation> Targets);
public sealed record MembershipContext(Guid TenantId, Guid CompanyId, bool CompanyUsable, Guid? MembershipId, bool ActiveMembership,
    IReadOnlyList<Guid> MembershipTierIds, IReadOnlyList<Guid> OrganizationUnitIds);
public sealed record EligibilityInput(IReadOnlyList<Guid> MembershipTierIds, IReadOnlyList<Guid> OrganizationUnitIds);
public sealed record EligibilityResult(Guid TenantId, bool CriteriaValid, IReadOnlyList<Guid> MembershipIds);
public interface ICommunityLookupReader
{
    Task<TargetValidationResult> ValidateAsync(Guid tenant, IReadOnlyList<TypedTarget> targets, CancellationToken ct);
    Task<MembershipContext> ContextAsync(Guid tenant, Guid company, CancellationToken ct);
    Task<EligibilityResult> EligibilityAsync(Guid tenant, EligibilityInput input, CancellationToken ct);
}
public sealed record ValidateCommunityTargetsQuery(Guid TenantId, IReadOnlyList<TypedTarget> Targets) : IQuery<TargetValidationResult>;
public sealed record GetCommunityMembershipQuery(Guid TenantId, Guid CompanyId) : IQuery<MembershipContext>;
public sealed record GetCommunityEligibilityQuery(Guid TenantId, EligibilityInput Input) : IQuery<EligibilityResult>;
public sealed class ValidateCommunityTargetsQueryHandler(ICommunityLookupReader reader) : IRequestHandler<ValidateCommunityTargetsQuery, TargetValidationResult>
{ public Task<TargetValidationResult> Handle(ValidateCommunityTargetsQuery q, CancellationToken ct) => reader.ValidateAsync(q.TenantId, q.Targets, ct); }
public sealed class GetCommunityMembershipQueryHandler(ICommunityLookupReader reader) : IRequestHandler<GetCommunityMembershipQuery, MembershipContext>
{ public Task<MembershipContext> Handle(GetCommunityMembershipQuery q, CancellationToken ct) => reader.ContextAsync(q.TenantId, q.CompanyId, ct); }
public sealed class GetCommunityEligibilityQueryHandler(ICommunityLookupReader reader) : IRequestHandler<GetCommunityEligibilityQuery, EligibilityResult>
{ public Task<EligibilityResult> Handle(GetCommunityEligibilityQuery q, CancellationToken ct) => reader.EligibilityAsync(q.TenantId, q.Input, ct); }
