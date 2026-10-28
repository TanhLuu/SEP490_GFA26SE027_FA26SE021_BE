using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.Business;

/// <summary>UnderReverification: the platform asked the company for documents again (no reason or documents are exposed).</summary>
public sealed record MembershipSummary([property: JsonIgnore] Membership Record, string? CompanyName, string? PackageName = null,
    bool UnderReverification = false, DateTimeOffset? CurrentTermStartsAt = null, DateTimeOffset? CurrentTermEndsAt = null)
{
    public Guid MembershipId => Record.MembershipId;
    public Guid TenantId => Record.TenantId;
    public Guid CompanyId => Record.CompanyId;
    public Guid? PackageId => Record.PackageId;
    public MembershipSourceType SourceType => Record.SourceType;
    public Guid? SourceId => Record.SourceId;
    public MembershipStatus Status => Record.Status;
    public DateTimeOffset? StartsAt => Record.StartsAt;
    public DateTimeOffset? EndsAt => Record.EndsAt;
    public DateTimeOffset? ActivatedAt => Record.ActivatedAt;
    public Guid? BillingInvoiceId => Record.BillingInvoiceId;
    public DateTimeOffset CreatedAt => Record.CreatedAt;
    public DateTimeOffset UpdatedAt => Record.UpdatedAt;
    public long Version => Record.Version;
}

public sealed record MembershipApplicationSummary([property: JsonIgnore] MembershipApplication Record, string? CompanyName)
{
    public Guid ApplicationId => Record.ApplicationId;
    public Guid TenantId => Record.TenantId;
    public Guid CompanyId => Record.CompanyId;
    public Guid? InvitationId => Record.InvitationId;
    public MembershipApplicationStatus Status => Record.Status;
    public Guid SubmittedByAccountId => Record.SubmittedByAccountId;
    public DateTimeOffset? SubmittedAt => Record.SubmittedAt;
    public Guid? ReviewedByAccountId => Record.ReviewedByAccountId;
    public DateTimeOffset? ReviewedAt => Record.ReviewedAt;
    public string? DecisionReason => Record.DecisionReason;
    public DateTimeOffset CreatedAt => Record.CreatedAt;
    public DateTimeOffset UpdatedAt => Record.UpdatedAt;
    public long Version => Record.Version;
}

/// <summary>Projects display identities only after the calling use case has authorized its records.</summary>
public sealed class MembershipDisplayReader(ICompanyStore store, TimeProvider? clock = null)
{
    private async Task<(Dictionary<Guid, string> Companies, Dictionary<Guid, string> Packages)> NamesAsync(
        Guid[] companies, Guid[] packages, CancellationToken ct)
    {
        // Bounded to the authorized result page; no directory enumeration or per-row query.
        var companyRows = companies.Length == 0 ? [] : await store.ListAsync<Company>(x => companies.Contains(x.CompanyId), ct);
        var packageRows = packages.Length == 0 ? [] : await store.ListAsync<MembershipPackage>(x => packages.Contains(x.PackageId), ct);
        return (companyRows.ToDictionary(x => x.CompanyId, x => string.IsNullOrWhiteSpace(x.DisplayName) ? x.LegalName : x.DisplayName),
            packageRows.ToDictionary(x => x.PackageId, x => x.Name));
    }
    public async Task<MembershipPage<MembershipSummary>> MembersAsync(MembershipPage<Membership> page, CancellationToken ct)
    {
        var companies = page.Items.Select(x => x.CompanyId).Distinct().ToArray();
        var ids = page.Items.Select(x => x.MembershipId).ToArray();
        var now = (clock ?? TimeProvider.System).GetUtcNow();
        var paid = ids.Length == 0 ? [] : await store.ListAsync<MembershipPackageSubscription>(x => ids.Contains(x.MembershipId)
            && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now, ct);
        var periods = paid.GroupBy(x => x.MembershipId).ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.StartsAt).First());
        var names = await NamesAsync(companies,
            page.Items.Where(x => x.PackageId.HasValue).Select(x => x.PackageId!.Value).Distinct().ToArray(), ct);
        var reverifying = companies.Length == 0 ? [] : (await store.ListAsync<CompanyVerificationCase>(x => companies.Contains(x.CompanyId)
                && x.Kind == VerificationCaseKind.REVERIFICATION && (x.Status == VerificationCaseStatus.AWAITING_OWNER
                    || x.Status == VerificationCaseStatus.SUBMITTED || x.Status == VerificationCaseStatus.UNDER_REVIEW), ct))
            .Select(x => x.CompanyId).ToHashSet();
        return new(page.Items.Select(x => new MembershipSummary(x, names.Companies.GetValueOrDefault(x.CompanyId),
            x.PackageId is { } id ? names.Packages.GetValueOrDefault(id) : null, reverifying.Contains(x.CompanyId),
            periods.GetValueOrDefault(x.MembershipId)?.StartsAt, periods.GetValueOrDefault(x.MembershipId)?.EndsAt)).ToArray(),
            page.Page, page.PageSize, page.Total);
    }
    public async Task<MembershipSummary> MemberAsync(Membership member, CancellationToken ct) =>
        (await MembersAsync(new([member], 1, 1, 1), ct)).Items[0];
    public async Task<MembershipPage<MembershipApplicationSummary>> ApplicationsAsync(MembershipPage<MembershipApplication> page, CancellationToken ct)
    {
        var names = await NamesAsync(page.Items.Select(x => x.CompanyId).Distinct().ToArray(), [], ct);
        return new(page.Items.Select(x => new MembershipApplicationSummary(x, names.Companies.GetValueOrDefault(x.CompanyId))).ToArray(),
            page.Page, page.PageSize, page.Total);
    }
    public async Task<MembershipPage<MembershipInvitationView>> InvitationsAsync(MembershipPage<MembershipInvitationView> page, CancellationToken ct)
    {
        var names = await NamesAsync(page.Items.Select(x => x.Invitation.CompanyId).Distinct().ToArray(), [], ct);
        return new(page.Items.Select(x => x with { CompanyName = names.Companies.GetValueOrDefault(x.Invitation.CompanyId) }).ToArray(),page.Page,page.PageSize,page.Total);
    }
}
