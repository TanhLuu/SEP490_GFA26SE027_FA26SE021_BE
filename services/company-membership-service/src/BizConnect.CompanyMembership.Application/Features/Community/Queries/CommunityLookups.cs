using BizConnect.CompanyMembership.Application.Abstractions.Messaging;
using MediatR;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries;
public sealed record TypedTarget(string Type, Guid Id);
public sealed record TargetValidation(string Type, Guid Id, bool IsValid);
public sealed record TargetValidationResult(Guid TenantId, IReadOnlyList<TargetValidation> Targets);
public sealed record MembershipContext(Guid TenantId, Guid CompanyId, bool CompanyUsable, Guid? MembershipId, bool ActiveMembership,
    IReadOnlyList<Guid> MembershipPackageIds);
[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record EligibilityInput;
public sealed record EligibilityResult(Guid TenantId, bool CriteriaValid, IReadOnlyList<Guid> MembershipIds);
public interface ICommunityLookupReader
{
    Task<TargetValidationResult> ValidateAsync(Guid tenant, IReadOnlyList<TypedTarget> targets, CancellationToken ct);
    Task<MembershipContext> ContextAsync(Guid tenant, Guid company, CancellationToken ct);
    Task<EligibilityResult> EligibilityAsync(Guid tenant, EligibilityInput input, CancellationToken ct);
    /// <summary>ACTIVE member companies of the tenant (paid term not ended), ordered by Company id.</summary>
    Task<IReadOnlyList<Guid>> ActiveMemberCompaniesAsync(Guid tenant, int skip, int take, CancellationToken ct, IReadOnlyList<Guid>? packageIds = null);
}
/// <summary>Business Owner accounts of one page of ACTIVE member companies (notification fan-out for Community).</summary>
public sealed record MemberOwnerAccounts(Guid TenantId, IReadOnlyList<Guid> AccountIds, int Page, bool HasMore, IReadOnlyList<Guid>? CompanyIds = null);
public sealed record GetMemberOwnerAccountsQuery(Guid TenantId, int Page, IReadOnlyList<Guid>? PackageIds = null) : IQuery<MemberOwnerAccounts>;
public sealed class GetMemberOwnerAccountsQueryHandler(ICommunityLookupReader reader, BizConnect.CompanyMembership.Application.Business.ICompanyOwnerLookup owners)
    : IRequestHandler<GetMemberOwnerAccountsQuery, MemberOwnerAccounts>
{
    public const int CompaniesPerPage = 100;
    public async Task<MemberOwnerAccounts> Handle(GetMemberOwnerAccountsQuery q, CancellationToken ct)
    {
        BizConnect.CompanyMembership.Application.Business.Rules.Require(q.Page is >= 1 and <= 10000, 400, "INVALID_PAGINATION");
        BizConnect.CompanyMembership.Application.Business.Rules.Require(q.PackageIds is null ||
            q.PackageIds.Count <= 200 && !q.PackageIds.Contains(Guid.Empty), 400, "INVALID_COMMUNITY_CRITERIA");
        // One extra row tells whether another page exists.
        var companies = await reader.ActiveMemberCompaniesAsync(q.TenantId, (q.Page - 1) * CompaniesPerPage, CompaniesPerPage + 1, ct, q.PackageIds);
        var current = companies.Take(CompaniesPerPage).ToArray();
        var accounts = current.Length == 0 ? [] : (await owners.LookupAsync(q.TenantId, current, ct)).Select(x => x.AccountId).Distinct().ToArray();
        return new(q.TenantId, accounts, q.Page, companies.Count > CompaniesPerPage, current);
    }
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
