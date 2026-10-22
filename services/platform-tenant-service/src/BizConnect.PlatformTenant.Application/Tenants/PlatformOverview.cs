using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Abstractions.Messaging;
using BizConnect.PlatformTenant.Application.Common;
using MediatR;

namespace BizConnect.PlatformTenant.Application.Tenants;

public sealed record TenantStatusCount(string Status, int Count);
public sealed record PlatformOverview(DateTimeOffset GeneratedAt, int TotalTenants, int ActiveTenants,
    int ExpiringWithin30Days, int ProvisioningTenants, IReadOnlyList<TenantStatusCount> StatusCounts);
public interface IPlatformOverviewReader
{
    Task<PlatformOverview> ReadAsync(CancellationToken ct);
}
public sealed record PlatformOverviewQuery : IQuery<PlatformOverview>;
public sealed class PlatformOverviewHandler(ICurrentAccount account, IPlatformOverviewReader reader)
    : IRequestHandler<PlatformOverviewQuery, PlatformOverview>
{
    public Task<PlatformOverview> Handle(PlatformOverviewQuery request, CancellationToken ct)
    {
        if (!account.IsSuperAdmin) throw new ForbiddenException("Chỉ quản trị nền tảng được xem tổng quan hệ thống.");
        return reader.ReadAsync(ct);
    }
}

public static class SubscriptionCoverage
{
    /// <summary>Paid contiguous terms extend coverage; a future term separated by a gap does not.</summary>
    public static DateTimeOffset? EndsAt(IEnumerable<(DateTimeOffset Start, DateTimeOffset End)> terms, DateTimeOffset now)
    {
        DateTimeOffset? covered = null;
        foreach (var (start, end) in terms.OrderBy(x => x.Start))
        {
            if (end <= now) continue;
            if (start > (covered ?? now)) break;
            if (covered is null || end > covered) covered = end;
        }
        return covered;
    }
}
