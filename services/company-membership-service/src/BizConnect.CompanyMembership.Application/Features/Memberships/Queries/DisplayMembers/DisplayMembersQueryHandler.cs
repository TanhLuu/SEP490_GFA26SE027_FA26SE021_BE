using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayMembers;
public sealed class DisplayMembersQueryHandler(ICompanyDataStore store, MediatR.ISender mediator, TimeProvider? clock = null) : MembershipDisplayReaderContext(store, mediator, clock), IRequestHandler<DisplayMembersQuery, MembershipPage<MembershipSummary>>
{
    public async Task<MembershipPage<MembershipSummary>> Handle(DisplayMembersQuery request, CancellationToken ct)
    {
        var page = request.page;
        var companies = page.Items.Select(x => x.CompanyId).Distinct().ToArray();
        var ids = page.Items.Select(x => x.MembershipId).ToArray();
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        var paid = ids.Length == 0 ? [] : await store.ListAsync<MembershipPackageSubscription>(x => ids.Contains(x.MembershipId) && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now, ct);
        var periods = paid.GroupBy(x => x.MembershipId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.StartsAt).First());
        var names = await NamesAsync(companies, page.Items.Where(x => x.PackageId.HasValue).Select(x => x.PackageId!.Value).Distinct().ToArray(), ct);
        var reverifying = companies.Length == 0 ? [] : (await store.ListAsync<CompanyVerificationCase>(x => companies.Contains(x.CompanyId) && x.Kind == VerificationCaseKind.REVERIFICATION && (x.Status == VerificationCaseStatus.AWAITING_OWNER || x.Status == VerificationCaseStatus.SUBMITTED || x.Status == VerificationCaseStatus.UNDER_REVIEW), ct)).Select(x => x.CompanyId).ToHashSet();
        return new(page.Items.Select(x => new MembershipSummary(x, names.Companies.GetValueOrDefault(x.CompanyId), x.PackageId is { } id ? names.Packages.GetValueOrDefault(id) : null, reverifying.Contains(x.CompanyId), periods.GetValueOrDefault(x.MembershipId)?.StartsAt, periods.GetValueOrDefault(x.MembershipId)?.EndsAt)).ToArray(), page.Page, page.PageSize, page.Total);
    }
}
