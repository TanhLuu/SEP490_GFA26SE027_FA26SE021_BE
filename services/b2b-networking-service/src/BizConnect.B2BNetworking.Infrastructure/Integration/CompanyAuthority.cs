using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Domain;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.Contracts.Company.V1;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace BizConnect.B2BNetworking.Infrastructure.Integration;

public sealed class CompanyAuthority(PrivateAuthorityClient http, B2BNetworkingDbContext db,
    IIntegrationEventProcessor inbox, IProjectionRepository projections, IConfiguration config) : ICompanyAuthority
{
    private static CompanySnapshot MapSnapshot(B2BCompanySnapshotResponse res) => new(
        Guid.Parse(res.CompanyId),
        res.DisplayName,
        string.IsNullOrEmpty(res.Description) ? null : res.Description,
        string.IsNullOrEmpty(res.LogoObjectKey) ? null : res.LogoObjectKey,
        res.ProfileVisibility,
        res.Status,
        res.SourceVersion,
        DateTimeOffset.Parse(res.UpdatedAt, CultureInfo.InvariantCulture),
        res.Industries.Select(i => new CompanySnapshotIndustry(Guid.Parse(i.IndustryId), i.IndustryName, i.IsPrimary)).ToArray(),
        res.Capabilities.Select(c => new CompanySnapshotCapability(Guid.Parse(c.CapabilityId), c.Name, c.Description, c.VisibilityLevel, c.Status)).ToArray(),
        res.Memberships.Select(m => new CompanySnapshotMembership(Guid.Parse(m.MembershipId), Guid.Parse(m.TenantId), string.IsNullOrEmpty(m.PackageId) ? null : Guid.Parse(m.PackageId), m.Status, m.SourceVersion, DateTimeOffset.Parse(m.UpdatedAt, CultureInfo.InvariantCulture))).ToArray()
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
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            snapshot = await http.GetAsync<CompanySnapshot>("company-membership-service", $"api/internal/b2b/companies/{company:D}", null, null, ct);
        }
        catch (RpcException) { throw new RequestFailure(503, "GRPC_AUTHORITY_REJECTED"); }

        if (snapshot.CompanyId != company) throw new RequestFailure(503, "COMPANY_INVALID_SNAPSHOT");
        await ApplyAsync(snapshot, ct);
        // The freshly received owner response is the current mutation decision, never a client/status claim.
        return snapshot.Status == "ACTIVE" && await db.Companies.AsNoTracking().AnyAsync(x => x.CompanyId == company && x.Status == "ACTIVE", ct);
    }

    public async Task RefreshDirectoryAsync(CancellationToken ct)
    {
        var pages = config.GetValue("B2BAuthorities:DirectoryMaxPages", 10);
        if (pages is < 1 or > 100) throw new RequestFailure(503, "COMPANY_SYNC_LIMIT_INVALID");
        Guid? after = null;
        for (var page = 0; page <= pages; page++)
        {
            CompanySnapshot[] snapshots;
            try
            {
                var (endpoint, token) = http.GetGrpcContext("company-membership-service");
                using var channel = http.Channel(endpoint);
                var grpcClient = new CompanyB2BDirectoryService.CompanyB2BDirectoryServiceClient(channel);
                var headers = new Metadata { { "Authorization", $"Bearer {token}" } };
                var res = await grpcClient.GetCompanyPageAsync(new GetCompanyPageRequest
                {
                    After = after?.ToString("D") ?? string.Empty,
                    Size = 100
                }, headers, deadline: http.Deadline, cancellationToken: ct);
                snapshots = res.Snapshots.Select(MapSnapshot).ToArray();
            }
            catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
                snapshots = await http.GetAsync<CompanySnapshot[]>("company-membership-service", "api/internal/b2b/companies?size=100" +
                    (after is null ? "" : "&after=" + after.Value.ToString("D")), null, null, ct);
            }
        catch (RpcException) { throw new RequestFailure(503, "GRPC_AUTHORITY_REJECTED"); }

            var ids = snapshots.Select(x => x.CompanyId).ToArray();
            if (ids.Length > 100 || ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length || ids.Any(x => after is not null && x.CompareTo(after.Value) <= 0))
                throw new RequestFailure(503, "COMPANY_INVALID_PAGE");
            if (ids.Length == 0) return;
            if (page == pages) throw new RequestFailure(503, "COMPANY_SYNC_LIMIT_EXCEEDED");
            foreach (var snapshot in snapshots) await ApplyAsync(snapshot, ct);
            after = ids.Max();
            if (ids.Length < 100) return;
        }
    }

    public async Task<ProjectionResult> ApplyAsync(CompanySnapshot s, CancellationToken ct)
    {
        if (s.CompanyId == Guid.Empty || s.SourceVersion < 0 || s.UpdatedAt == default ||
            string.IsNullOrWhiteSpace(s.DisplayName) || s.DisplayName.Length > 255 || s.Description?.Length > 100000 ||
            s.LogoObjectKey?.Length > 500 || s.Status is not ("ACTIVE" or "SUSPENDED" or "DEACTIVATED" or "PENDING_VERIFICATION") ||
            s.ProfileVisibility is not ("PUBLIC" or "PRIVATE" or "MEMBERS_ONLY" or "CONNECTED_ONLY") ||
            s.Industries is null || s.Capabilities is null || s.Memberships is null ||
            s.Industries.Count > 100 || s.Capabilities.Count > 1000 || s.Memberships.Count > 1000 ||
            s.Industries.Any(x => x.IndustryId == Guid.Empty || string.IsNullOrWhiteSpace(x.IndustryName) || x.IndustryName.Length > 200) ||
            s.Industries.Select(x => x.IndustryId).Distinct().Count() != s.Industries.Count ||
            s.Capabilities.Any(x => x.CapabilityId == Guid.Empty || string.IsNullOrWhiteSpace(x.Name) || x.Name.Length > 200 || x.Description is null ||
                x.VisibilityLevel is not ("PUBLIC" or "PRIVATE" or "MEMBERS_ONLY" or "CONNECTED_ONLY") || x.Status is not ("ACTIVE" or "ARCHIVED")) ||
            s.Capabilities.Select(x => x.CapabilityId).Distinct().Count() != s.Capabilities.Count ||
            s.Memberships.Any(x => x.MembershipId == Guid.Empty || x.TenantId == Guid.Empty || x.PackageId == Guid.Empty || x.SourceVersion < 0 || x.UpdatedAt == default || string.IsNullOrWhiteSpace(x.Status) || x.Status.Length > 30) ||
            s.Memberships.Select(x => x.MembershipId).Distinct().Count() != s.Memberships.Count)
            throw new RequestFailure(503, "COMPANY_INVALID_SNAPSHOT");
        var payload = JsonSerializer.Serialize(s);
        var id = new Guid(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(payload)).AsSpan(0, 16));
        var envelope = new IntegrationEnvelope(id, "company.b2b.snapshot.v1", "company-membership-service", "Company", s.CompanyId, 1, payload, s.UpdatedAt.ToUniversalTime());
        return await inbox.ProcessAsync(envelope, async token =>
        {
            var current = await db.Companies.FindAsync([s.CompanyId], token);
            if (current is null || s.SourceVersion > current.SourceVersion)
            {
                // Industry has no separate version column: its ordering belongs to the Company snapshot.
                await projections.ReplaceIndustriesAsync(s.CompanyId, s.Industries.Select(x => new CompanyIndustryProjection
                    { CompanyId = s.CompanyId, IndustryId = x.IndustryId, IndustryName = x.IndustryName, IsPrimary = x.IsPrimary }).ToArray(), token);
                await projections.UpsertAsync(new CompanySearchProjection { CompanyId = s.CompanyId, DisplayName = s.DisplayName,
                    Description = s.Description, LogoObjectKey = s.LogoObjectKey, ProfileVisibility = s.ProfileVisibility, Status = s.Status,
                    SourceVersion = s.SourceVersion, UpdatedAt = s.UpdatedAt }, token);
                foreach (var c in s.Capabilities)
                {
                    var permitted = c.VisibilityLevel is "PUBLIC" or "MEMBERS_ONLY";
                    await projections.UpsertAsync(new CompanyCapabilityProjection { CapabilityId = c.CapabilityId, CompanyId = s.CompanyId,
                        Name = permitted ? c.Name : "[redacted]", Description = permitted ? c.Description : "", VisibilityLevel = c.VisibilityLevel,
                        Status = permitted ? c.Status : "ARCHIVED", SourceVersion = s.SourceVersion, UpdatedAt = s.UpdatedAt }, token);
                }
            }
            foreach (var m in s.Memberships)
                await projections.UpsertAsync(new CompanyMembershipProjection { MembershipId = m.MembershipId, CompanyId = s.CompanyId,
                    TenantId = m.TenantId, PackageId = m.PackageId, Status = m.Status, SourceVersion = m.SourceVersion, UpdatedAt = m.UpdatedAt }, token);
        }, ct);
    }
}
