using System.Globalization;
using BizConnect.InsightsAudit.Application.Features.MemberEngagement;
using BizConnect.InsightsAudit.Domain.Rules;

namespace BizConnect.InsightsAudit.Infrastructure.External;

/// <summary>Reads what is open to one member from its owners. An owner that cannot be read is reported as missing.</summary>
public sealed class OwnerMemberOpportunities(OwnerProjectionSync owners, TimeProvider clock) : IMemberOpportunities
{
    private sealed record Period(DateTimeOffset Start, DateTimeOffset End, Guid PackageId);
    // Every field the owners send is declared: an unknown field is refused as a changed contract.
    private sealed record Membership(Guid TenantId, Guid CompanyId, DateTimeOffset WindowStart, DateTimeOffset WindowEnd, DateTimeOffset CapturedAt,
        Dictionary<string, decimal>? Signals, Guid? MembershipId, Dictionary<string, bool>? Availability, MembershipRenewalFact? Renewal, Period[]? MembershipPeriods);
    private sealed record Community(Guid TenantId, Guid CompanyId, DateTimeOffset CapturedAt, OpenItem[]? Events, OpenItem[]? Surveys, OpenItem[]? Votes);
    private sealed record Need(Guid Id, string Title, string NeedType, string? CompanyName, string Industry, DateTimeOffset? PublishedAt);
    private sealed record Trade(Guid TenantId, Guid CompanyId, DateTimeOffset CapturedAt, int OwnActiveNeeds, Need[]? PeerNeeds);

    public async Task<MemberOpportunities> ReadAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        var correlation = Guid.NewGuid();
        var now = clock.GetUtcNow();
        var end = new DateTimeOffset(now.UtcTicks - now.UtcTicks % TimeSpan.TicksPerMinute, TimeSpan.Zero);
        string At(DateTimeOffset value) => Uri.EscapeDataString(value.ToString("O", CultureInfo.InvariantCulture));
        var tradeTask = Optional(async () =>
        {
            var value = await owners.GetAsync<Trade>("b2b-networking-service", tenant, $"api/internal/insights/member-opportunities/{company:D}?tenantId={tenant:D}", correlation, ct);
            Valid(value.TenantId == tenant && value.CompanyId == company && value.OwnActiveNeeds >= 0 && value.PeerNeeds is { Length: <= 10 }
                && value.PeerNeeds.All(n => n.Id != Guid.Empty && Title(n.Title) && n.NeedType is "BUY" or "SELL" && Title(n.Industry)));
            return new TradeOpenings(value.OwnActiveNeeds, value.PeerNeeds!.Select(n => new PeerNeed(n.Id, n.Title, n.NeedType, n.CompanyName, n.Industry)).ToArray());
        });
        var membership = await Optional(async () =>
        {
            var value = await owners.GetAsync<Membership>("company-membership-service", tenant,
                $"api/internal/insights/engagement-signals/{company:D}?tenantId={tenant:D}&start={At(end.AddDays(-30))}&end={At(end)}&expiringWithinDays=30", correlation, ct);
            Valid(value.TenantId == tenant && value.CompanyId == company && value.MembershipId is { } id && id != Guid.Empty && value.Renewal is not null
                && value.MembershipPeriods is { Length: <= 64 });
            return value;
        });
        // Which surveys and votes are open to the member depends on its membership and package.
        var community = membership is null ? null : await Optional(async () =>
        {
            var packages = membership.MembershipPeriods!.OrderByDescending(p => p.End).Select(p => p.PackageId).Take(1);
            var value = await owners.GetAsync<Community>("community-event-service", tenant, $"api/internal/insights/member-opportunities/{company:D}?tenantId={tenant:D}&membershipId={membership.MembershipId:D}"
                + string.Concat(packages.Select(p => $"&packageIds={p:D}")), correlation, ct);
            bool Items(OpenItem[]? items) => items is { Length: <= 10 } && items.All(i => i.Id != Guid.Empty && Title(i.Title));
            Valid(value.TenantId == tenant && value.CompanyId == company && Items(value.Events) && Items(value.Surveys) && Items(value.Votes));
            return new CommunityOpenings(value.Events!, value.Surveys!, value.Votes!);
        });
        return new(membership is null ? null : new(membership.Renewal!.EndsAt, membership.Renewal.Renewed), community, await tradeTask);
    }

    private static async Task<T?> Optional<T>(Func<Task<T>> read) where T : class
    {
        try { return await read(); }
        catch (InsightsFailure) { return null; }
    }
    private static bool Title(string? value) => value is { Length: > 0 and <= 500 };
    private static void Valid(bool ok) => ReportingRules.Require(ok, "SOURCE_CONTRACT_INVALID", InsightsFailureKind.Unavailable);
}
