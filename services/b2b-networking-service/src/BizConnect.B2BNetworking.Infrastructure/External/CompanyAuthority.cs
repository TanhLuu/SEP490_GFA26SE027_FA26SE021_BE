using BizConnect.B2BNetworking.Application.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.Contracts.Company.V1;
using BizConnect.Tenancy;
using Grpc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace BizConnect.B2BNetworking.Infrastructure.External;

public sealed class CompanyAuthority(PrivateAuthorityClient http, B2BNetworkingDbContext db,
    IIntegrationEventProcessor inbox, IProjectionStore projections, CompanyDirectoryReader directory, ILogger<CompanyAuthority>? logger = null) : ICompanyAuthority
{
    internal static CompanySnapshot MapSnapshot(B2BCompanySnapshotResponse res) => new(
        Guid.Parse(res.CompanyId),
        res.DisplayName,
        string.IsNullOrEmpty(res.Description) ? null : res.Description,
        string.IsNullOrEmpty(res.LogoObjectKey) ? null : res.LogoObjectKey,
        res.Status,
        res.SourceVersion,
        DateTimeOffset.Parse(res.UpdatedAt, CultureInfo.InvariantCulture),
        res.Industries.Select(i => new CompanySnapshotIndustry(Guid.Parse(i.IndustryId), i.IndustryName)).ToArray(),
        res.Memberships.Select(m => new CompanySnapshotMembership(Guid.Parse(m.MembershipId), Guid.Parse(m.TenantId), string.IsNullOrEmpty(m.PackageId) ? null : Guid.Parse(m.PackageId), m.Status, m.SourceVersion, DateTimeOffset.Parse(m.UpdatedAt, CultureInfo.InvariantCulture),
            string.IsNullOrEmpty(m.LastCancelledAt) ? null : DateTimeOffset.Parse(m.LastCancelledAt, CultureInfo.InvariantCulture))).ToArray()
    );

    public async Task<bool> RefreshAsync(Guid company, CancellationToken ct)
    {
        CompanySnapshot snapshot;
        try
        {
            var (endpoint, token) = http.GetGrpcContext("company-membership-service");
            using var channel = http.Channel(endpoint);
            var grpcClient = new CompanyB2BDirectoryService.CompanyB2BDirectoryServiceClient(channel);
            var headers = new Metadata { { "Authorization", $"Bearer {token}" } };
            var res = await grpcClient.GetCompanySnapshotAsync(new GetCompanySnapshotRequest { CompanyId = company.ToString("D") }, headers, deadline: http.Deadline, cancellationToken: ct);
            snapshot = MapSnapshot(res);
        }
        catch (RpcException) { throw new RequestFailure(503, "GRPC_AUTHORITY_REJECTED"); }

        if (snapshot.CompanyId != company) throw new RequestFailure(503, "COMPANY_INVALID_SNAPSHOT");
        await ApplyAsync(snapshot, ct);
        // The freshly received owner response is the current mutation decision, never a client/status claim.
        return snapshot.Status == "ACTIVE" && await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == company && x.Status == "ACTIVE", ct);
    }

    public async Task RefreshDirectoryAsync(Guid? tenant, CancellationToken ct)
    {
        var snapshots = await directory.ReadAsync(tenant, ct);
        foreach (var page in snapshots.Chunk(100)) await ApplyPageAsync(page, ct);
    }

    // A snapshot carries the company's memberships in every association. The request that triggers the refresh may be
    // limited to one association (its route), and row-level security then refuses the other rows: the copy is always
    // written service-wide. The caller's own scope is back as soon as these methods return.
    public async Task ApplyPageAsync(IReadOnlyList<CompanySnapshot> snapshots, CancellationToken ct)
    {
        using var everyAssociation = TenantData.ForSystem();
        var timer = Stopwatch.StartNew();
        var envelopes = snapshots.Select(Envelope).ToArray();
        var encoded = timer.Elapsed.TotalMilliseconds;
        var processed = await inbox.ProcessedAsync(envelopes, ct);
        var checkedAt = timer.Elapsed.TotalMilliseconds;
        for (var i = 0; i < snapshots.Count; i++)
            if (!processed.Contains(envelopes[i].EventId))
                await inbox.ProcessAsync(envelopes[i], token => ApplyProjectionAsync(snapshots[i], token), ct);
        logger?.LogDebug("B2B projection page: {Snapshots} snapshots, {Duplicates} duplicates, encode/hash {EncodeMs} ms, inbox {InboxMs} ms, apply {ApplyMs} ms",
            snapshots.Count, processed.Count, encoded, checkedAt - encoded, timer.Elapsed.TotalMilliseconds - checkedAt);
    }

    public async Task<ProjectionResult> ApplyAsync(CompanySnapshot s, CancellationToken ct)
    {
        using var everyAssociation = TenantData.ForSystem();
        return await inbox.ProcessAsync(Envelope(s), token => ApplyProjectionAsync(s, token), ct);
    }

    private static IntegrationEnvelope Envelope(CompanySnapshot s)
    {
        if (s.CompanyId == Guid.Empty || s.SourceVersion < 0 || s.UpdatedAt == default ||
            string.IsNullOrWhiteSpace(s.DisplayName) || s.DisplayName.Length > 255 || s.Description?.Length > 100000 ||
            s.LogoObjectKey?.Length > 500 || s.Status is not ("ACTIVE" or "SUSPENDED" or "PENDING_VERIFICATION") ||
            s.Industries is null || s.Memberships is null ||
            s.Industries.Count > 100 || s.Memberships.Count > 1000 ||
            s.Industries.Any(x => x.IndustryId == Guid.Empty || string.IsNullOrWhiteSpace(x.IndustryName) || x.IndustryName.Length > 200) ||
            s.Industries.Select(x => x.IndustryId).Distinct().Count() != s.Industries.Count ||
            s.Memberships.Any(x => x.MembershipId == Guid.Empty || x.TenantId == Guid.Empty || x.PackageId == Guid.Empty || x.SourceVersion < 0 || x.UpdatedAt == default || string.IsNullOrWhiteSpace(x.Status) || x.Status.Length > 30) ||
            s.Memberships.Select(x => x.MembershipId).Distinct().Count() != s.Memberships.Count)
            throw new RequestFailure(503, "COMPANY_INVALID_SNAPSHOT");
        var payload = JsonSerializer.Serialize(s);
        var id = new Guid(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)).AsSpan(0, 16));
        return new IntegrationEnvelope(id, "company.b2b.snapshot.v1", "company-membership-service", "Company", s.CompanyId, 1, payload, s.UpdatedAt.ToUniversalTime());
    }

    private async Task ApplyProjectionAsync(CompanySnapshot s, CancellationToken token)
    {
            var current = await db.Companies.FindAsync([s.CompanyId], token);
            if (current is null || s.SourceVersion > current.SourceVersion)
            {
                // Industry has no separate version column: its ordering belongs to the Company snapshot.
                await projections.ReplaceIndustriesAsync(s.CompanyId, s.Industries.Select(x => new CompanyIndustryProjection
                    { CompanyId = s.CompanyId, IndustryId = x.IndustryId, IndustryName = x.IndustryName }).ToArray(), token);
                await projections.UpsertAsync(new CompanySearchProjection { CompanyId = s.CompanyId, DisplayName = s.DisplayName,
                    Description = s.Description, LogoObjectKey = s.LogoObjectKey, Status = s.Status,
                    SourceVersion = s.SourceVersion, UpdatedAt = s.UpdatedAt }, token);
            }
            foreach (var m in s.Memberships)
                await projections.UpsertAsync(new CompanyMembershipProjection { MembershipId = m.MembershipId, CompanyId = s.CompanyId,
                    TenantId = m.TenantId, PackageId = m.PackageId, Status = m.Status, SourceVersion = m.SourceVersion, UpdatedAt = m.UpdatedAt }, token, m.LastCancelledAt);
    }
}
