using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;
public sealed class LookupCompaniesQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyOwnerLookup owners, ICompanyQueryStore queries) : IRequestHandler<LookupCompaniesQuery, MembershipPage<CompanyLookupItem>>
{
    public async Task<MembershipPage<CompanyLookupItem>> Handle(LookupCompaniesQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var search = request.Search;
        var page = request.PageNumber;
        var pageSize = request.PageSize;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        Rules.Require(page is >= 1 and <= 1000 && pageSize is >= 1 and <= 20, 400, "INVALID_PAGINATION");
        var term = search?.Trim() ?? "";
        Rules.Require(term.Length is >= 2 and <= 255 && !term.Any(char.IsControl), 400, "INVALID_SEARCH");
        // Search only Company-owned ACTIVE identities, then intersect live IAM owner authority.
        // Bounded pages protect the private contract; never query IAM persistence directly.
        var folded = SearchText.Fold(term);
        var matches = new List<CompanyLookupItem>();
        var examined = 0;
        for (var batch = 1;; batch++)
        {
            var candidates = await queries.PageAsync<Company>(x => x.Status == CompanyStatus.ACTIVE, x => x.CompanyId, batch, 100, ct);
            examined += candidates.Items.Count;
            Rules.Require(examined <= 10000, 503, "BUSINESS_LOOKUP_CAPACITY_EXCEEDED");
            if (candidates.Items.Count == 0)
                break;
            var live = await owners.LookupAsync(tenantId, candidates.Items.Select(x => x.CompanyId).ToArray(), ct);
            foreach (var company in candidates.Items)
            {
                var activeOwners = live.Where(x => x.CompanyId == company.CompanyId).ToArray();
                var byEmail = activeOwners.FirstOrDefault(x => x.Email.Contains(term, StringComparison.OrdinalIgnoreCase));
                if (activeOwners.Length > 0 && (byEmail is not null || SearchText.Fold(company.DisplayName).Contains(folded, StringComparison.Ordinal) || SearchText.Fold(company.LegalName).Contains(folded, StringComparison.Ordinal)))
                    matches.Add(new(company.CompanyId, company.DisplayName, MembershipInvitationActions.MaskEmail((byEmail ?? activeOwners[0]).Email, term)));
            }

            if (examined >= candidates.Total)
                break;
        }

        var ordered = matches.OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.CompanyId).ToArray();
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        var ids = items.Select(x => x.CompanyId).ToArray();
        var now = clock.GetUtcNow();
        // Shown next to each suggestion: a company that could not accept is not invited (an expired member buys a package
        // again instead of joining again), nor one with an open request or invitation.
        var members = (await store.ListAsync<Membership>(x => x.TenantId == tenantId && ids.Contains(x.CompanyId) && x.Status != MembershipStatus.CANCELLED, ct)).Select(x => x.CompanyId).ToHashSet();
        var applied = (await store.ListAsync<MembershipApplication>(x => x.TenantId == tenantId && ids.Contains(x.CompanyId) && x.Status == MembershipApplicationStatus.SUBMITTED && (x.ExpiresAt == null || x.ExpiresAt > now), ct)).Select(x => x.CompanyId).ToHashSet();
        var invited = (await store.ListAsync<MembershipInvitation>(x => x.TenantId == tenantId && ids.Contains(x.CompanyId) && x.Status == MembershipInvitationStatus.PENDING && x.ExpiresAt > now, ct)).Select(x => x.CompanyId).ToHashSet();
        return new(items.Select(x => x with { Relationship = members.Contains(x.CompanyId) ? "MEMBER" : applied.Contains(x.CompanyId) ? "APPLIED" : invited.Contains(x.CompanyId) ? "INVITED" : null }).ToArray(), page, pageSize, ordered.Length);
    }
}
