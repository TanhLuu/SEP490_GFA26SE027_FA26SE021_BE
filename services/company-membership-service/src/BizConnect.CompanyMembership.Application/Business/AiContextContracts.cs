namespace BizConnect.CompanyMembership.Application.Business;

// Only owning-service versions and public profile fields cross the boundary.
public sealed record AiMembershipSnapshot(Guid TenantId, Guid CompanyId, Guid MembershipId,
    long CompanyVersion, long MembershipVersion, bool Eligible, string? DisplayName, string? Description,
    IReadOnlyList<string> Industries, IReadOnlyList<string> Capabilities, IReadOnlyList<string> Products);
public interface IAiMembershipSnapshotSource
{
    Task<IReadOnlyList<AiMembershipSnapshot>> PageAsync(Guid tenantId, int page, int size, CancellationToken ct);
}
public interface IAiMembershipProjectionClient
{
    Task SendAsync(AiMembershipSnapshot snapshot, CancellationToken ct);
}
public sealed record AiContextSyncResult(int Sent, int? NextPage);
public sealed class AiContextSync(IAiMembershipSnapshotSource source, IAiMembershipProjectionClient client)
{
    public async Task<AiContextSyncResult> RunAsync(Guid tenant, int page, int size, int maxPages, CancellationToken ct)
    {
        Rules.Require(tenant != Guid.Empty && maxPages is >= 1 and <= 100 && page + maxPages <= 100001,
            400, "AI_SYNC_INVALID_INPUT");
        Rules.Page(page, size);
        var sent = 0;
        for (var offset = 0; offset < maxPages; offset++)
        {
            var rows = await source.PageAsync(tenant, page + offset, size, ct);
            foreach (var row in rows) { await client.SendAsync(row, ct); sent++; }
            if (rows.Count < size) return new(sent, null);
        }
        return new(sent, page + maxPages);
    }
}
