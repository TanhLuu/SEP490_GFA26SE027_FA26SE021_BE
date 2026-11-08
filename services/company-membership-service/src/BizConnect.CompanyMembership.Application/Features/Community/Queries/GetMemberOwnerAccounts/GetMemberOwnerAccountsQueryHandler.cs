using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Community;
using BizConnect.CompanyMembership.Application.Features.Companies;
namespace BizConnect.CompanyMembership.Application.Features.Community.Queries.GetMemberOwnerAccounts;
public sealed class GetMemberOwnerAccountsQueryHandler(ICommunityLookupReader reader, BizConnect.CompanyMembership.Application.Features.Companies.ICompanyOwnerLookup owners) : IRequestHandler<GetMemberOwnerAccountsQuery, MemberOwnerAccounts>
{
    public const int CompaniesPerPage = 100;
    public async Task<MemberOwnerAccounts> Handle(GetMemberOwnerAccountsQuery q, CancellationToken ct)
    {
        BizConnect.CompanyMembership.Application.Common.Rules.Require(q.Page is >= 1 and <= 10000, 400, "INVALID_PAGINATION");
        BizConnect.CompanyMembership.Application.Common.Rules.Require(q.PackageIds is null || q.PackageIds.Count <= 200 && !q.PackageIds.Contains(Guid.Empty), 400, "INVALID_COMMUNITY_CRITERIA");
        BizConnect.CompanyMembership.Application.Common.Rules.Require(q.ExpiringWithinDays is null or (>= 1 and <= 90), 400, "INVALID_COMMUNITY_CRITERIA");
        // One extra row tells whether another page exists.
        Rules.Require(q.TenantId != Guid.Empty, 400, "INVALID_COMMUNITY_TARGETS");
        var companies = await reader.ActiveMemberCompaniesAsync(q.TenantId, (q.Page - 1) * CompaniesPerPage, CompaniesPerPage + 1, ct, q.PackageIds, q.ExpiringWithinDays);
        var current = companies.Take(CompaniesPerPage).ToArray();
        var found = current.Length == 0 ? [] : await owners.LookupAsync(q.TenantId, current, ct);
        var pairs = found.Select(x => new MemberOwner(x.CompanyId, x.AccountId)).Distinct().ToArray();
        return new(q.TenantId, pairs.Select(x => x.AccountId).Distinct().ToArray(), q.Page, companies.Count > CompaniesPerPage, current, pairs);
    }
}
