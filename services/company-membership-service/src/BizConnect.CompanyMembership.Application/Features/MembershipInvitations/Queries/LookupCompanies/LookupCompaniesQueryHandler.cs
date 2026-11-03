using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.LookupCompanies;
public sealed class LookupCompaniesQueryHandler(MembershipInvitationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ICompanyOwnerLookup owners, ICompanyQueryStore queries) : IRequestHandler<LookupCompaniesQuery, MembershipPage<CompanyLookupItem>>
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
                if (activeOwners.Length > 0 && (byEmail is not null || company.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase) || company.LegalName.Contains(term, StringComparison.OrdinalIgnoreCase)))
                    matches.Add(new(company.CompanyId, company.DisplayName, MembershipInvitationActions.MaskEmail((byEmail ?? activeOwners[0]).Email, term)));
            }

            if (examined >= candidates.Total)
                break;
        }

        var ordered = matches.OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.CompanyId).ToArray();
        var items = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
        var ids = items.Select(x => x.CompanyId).ToArray();
        var now = clock.GetUtcNow();
        // Shown next to each suggestion so the administrator does not invite a member or re-invite while one is open.
        var members = (await store.ListAsync<Membership>(x => x.TenantId == tenantId && ids.Contains(x.CompanyId) && (x.Status == MembershipStatus.ACTIVE || x.Status == MembershipStatus.PENDING_FEE || x.Status == MembershipStatus.SUSPENDED), ct)).Select(x => x.CompanyId).ToHashSet();
        var invited = (await store.ListAsync<MembershipInvitation>(x => x.TenantId == tenantId && ids.Contains(x.CompanyId) && x.Status == MembershipInvitationStatus.PENDING && (x.ExpiresAt == null || x.ExpiresAt > now), ct)).Select(x => x.CompanyId).ToHashSet();
        return new(items.Select(x => x with { Relationship = members.Contains(x.CompanyId) ? "MEMBER" : invited.Contains(x.CompanyId) ? "INVITED" : null }).ToArray(), page, pageSize, ordered.Length);
    }
}
