using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;

/// <summary>Adds company/package names and current-term facts to an authorized page of memberships, applications or invitations.</summary>
public sealed class MembershipDisplayReaderActions(ICompanyDataStore store, TimeProvider? clock = null)
{
    public async Task<(Dictionary<Guid, string> Companies, Dictionary<Guid, string> Packages, HashSet<Guid> Suspended)> NamesAsync(Guid[] companies, Guid[] packages, Guid[] tenants, CancellationToken ct)
    {
        // Bounded to the authorized result page; no directory enumeration or per-row query.
        var companyRows = companies.Length == 0 ? [] : await store.ListAsync<Company>(x => companies.Contains(x.CompanyId), ct);
        var packageRows = packages.Length == 0 ? [] : await store.ListAsync<MembershipPackage>(x => packages.Contains(x.PackageId), tenants, ct);
        return (companyRows.ToDictionary(x => x.CompanyId, x => string.IsNullOrWhiteSpace(x.DisplayName) ? x.LegalName : x.DisplayName), packageRows.ToDictionary(x => x.PackageId, x => x.Name), companyRows.Where(x => x.Status == CompanyStatus.SUSPENDED).Select(x => x.CompanyId).ToHashSet());
    }

    public async Task<MembershipPage<MembershipSummary>> MembersAsync(MembershipPage<Membership> page, CancellationToken ct)
    {
        var companies = page.Items.Select(x => x.CompanyId).Distinct().ToArray();
        var ids = page.Items.Select(x => x.MembershipId).ToArray();
        // Packages and paid terms are stored with the memberships of this page.
        var tenants = page.Items.Select(x => x.TenantId).Distinct().ToArray();
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        var paid = ids.Length == 0 ? [] : await store.ListAsync<MembershipPackageSubscription>(x => ids.Contains(x.MembershipId) && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now, tenants, ct);
        var periods = paid.GroupBy(x => x.MembershipId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.StartsAt).First());
        var names = await NamesAsync(companies, page.Items.Where(x => x.PackageId.HasValue).Select(x => x.PackageId!.Value).Distinct().ToArray(), tenants, ct);
        var open = companies.Length == 0 ? [] : (await store.ListAsync<CompanyVerificationCase>(x => companies.Contains(x.CompanyId) && x.Kind == VerificationCaseKind.REVERIFICATION && (x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED), ct));
        var reverifying = new HashSet<Guid>();
        // Optional documents a company adds on its own are between the company and the platform: associations are not told.
        foreach (var item in open)
            if (!await CompanyVerificationActions.SelfSubmittedAsync(store, item, ct))
                reverifying.Add(item.CompanyId);
        return new(page.Items.Select(x => new MembershipSummary(x, names.Companies.GetValueOrDefault(x.CompanyId), x.PackageId is { } id ? names.Packages.GetValueOrDefault(id) : null, reverifying.Contains(x.CompanyId), periods.GetValueOrDefault(x.MembershipId)?.StartsAt, periods.GetValueOrDefault(x.MembershipId)?.EndsAt, names.Suspended.Contains(x.CompanyId))).ToArray(), page.Page, page.PageSize, page.Total);
    }

    public async Task<MembershipSummary> MemberAsync(Membership member, CancellationToken ct) => (await MembersAsync(new([member], 1, 1, 1), ct)).Items[0];

    public async Task<MembershipPage<MembershipApplicationSummary>> ApplicationsAsync(MembershipPage<MembershipApplication> page, CancellationToken ct)
    {
        var names = await NamesAsync(page.Items.Select(x => x.CompanyId).Distinct().ToArray(), [], [], ct);
        return new(page.Items.Select(x => new MembershipApplicationSummary(x, names.Companies.GetValueOrDefault(x.CompanyId))).ToArray(), page.Page, page.PageSize, page.Total);
    }

    public async Task<MembershipPage<MembershipInvitationView>> InvitationsAsync(MembershipPage<MembershipInvitationView> page, CancellationToken ct)
    {
        var names = await NamesAsync(page.Items.Select(x => x.Invitation.CompanyId).Distinct().ToArray(), [], [], ct);
        return new(page.Items.Select(x => x with { CompanyName = names.Companies.GetValueOrDefault(x.Invitation.CompanyId) }).ToArray(), page.Page, page.PageSize, page.Total);
    }

    /// <summary>A membership the company owner may act on; 404 when it is not theirs.</summary>
    public async Task<Membership> OwnedAsync(IBusinessActor actor, Guid company, Guid id, CancellationToken ct)
    {
        await actor.OwnerAsync(company, ct);
        return await store.FindAsync<Membership>(x => x.CompanyId == company && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
}
