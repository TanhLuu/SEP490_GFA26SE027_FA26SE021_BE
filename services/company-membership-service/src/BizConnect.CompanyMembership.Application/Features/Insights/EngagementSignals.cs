using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Insights.Queries.ReadEngagementSignals;
namespace BizConnect.CompanyMembership.Application.Features.Insights;
/// <summary>Membership eligibility and renewal are separate from activity points.</summary>
public sealed record EngagementSignals(Guid TenantId, Guid CompanyId, DateTimeOffset WindowStart, DateTimeOffset WindowEnd, DateTimeOffset CapturedAt, IReadOnlyDictionary<string, decimal> Signals, Guid? MembershipId = null, IReadOnlyDictionary<string, bool>? Availability = null, MembershipRenewal? Renewal = null, IReadOnlyList<EngagementMembershipPeriod>? MembershipPeriods = null, DateTimeOffset? JoinedAt = null);
public sealed record MembershipRenewal(string Status, DateTimeOffset? EndsAt, bool Renewed);
public sealed record EngagementMembershipPeriod(DateTimeOffset Start, DateTimeOffset End, Guid PackageId);
public interface IEngagementSignalReader
{
    Task<T> ReadAsync<T>(ReadEngagementSignalsQuery request, Func<MembershipPackageSubscription[], Guid[]> versionIdsFor, Func<EngagementSignalSnapshot, T> select, CancellationToken ct);
}

public sealed record EngagementMember(Guid TenantId, Guid CompanyId, Guid MembershipId, string? CompanyName = null);
public sealed record EngagementMemberPage(IReadOnlyList<EngagementMember> Items, Guid? Next);
/// <summary>Active or expired memberships with paid term history, keyset-paged by membership id; tenant null = platform scope.</summary>
public interface IEngagementMemberReader
{
    Task<EngagementMemberPage> ActiveAsync(Guid? tenant, Guid? after, int size, CancellationToken ct);
}

public sealed record EngagementSignalSnapshot(DateTimeOffset Captured, Guid? MemberId, MembershipPackageSubscription[] Terms, IReadOnlyDictionary<Guid, MembershipPackageVersion> Versions, DateTimeOffset? JoinedAt = null);
