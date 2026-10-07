using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Voting;

namespace BizConnect.CommunityEvent.API.Integration;

// Uses existing owner/association HTTP contracts with the original IAM bearer; no sibling database access.
public sealed class CompanyMembershipClient(HttpClient http, IHttpContextAccessor accessor, IConfiguration config,
    IHostEnvironment environment, ICurrentActor actor) : IEventParticipantBoundary, IContentMembershipBoundary,
    IVotingEligibilityProvider, IVotingMembershipResolver
{
    private sealed record Membership(Guid Id, Guid Tenant, Guid Company, Guid Tier, string Status);
    public async Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
    {
        var (usable, memberships) = await OwnedAsync(accountId, companyId, ct);
        var membership = One(memberships.Where(x => x.Tenant == tenantId));
        return new(tenantId, accountId, companyId, usable, membership?.Id, usable && membership?.Status == "ACTIVE");
    }
    public async Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct)
    {
        if (companyId is null) return ContentReaderContext.AccountOnly(tenantId, accountId);
        var (usable, memberships) = await OwnedAsync(accountId, companyId.Value, ct);
        var member = One(memberships.Where(x => x.Tenant == tenantId));
        // No owner-facing unit participation contract exists: never invent positive unit membership.
        return new(tenantId, accountId, companyId, usable, usable && member?.Status == "ACTIVE",
            usable && member?.Status == "ACTIVE" ? [member.Tier] : [], [], OrganizationUnitsVerified: false);
    }
    async Task<VotingMembershipIdentity?> IVotingMembershipResolver.ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
    {
        var (usable, memberships) = await OwnedAsync(accountId, companyId, ct);
        var member = One(memberships.Where(x => x.Tenant == tenantId));
        // Eligibility is frozen at OPEN. Do not re-evaluate membership status here.
        return usable && member is not null ? new(tenantId, accountId, companyId, member.Id) : null;
    }
    public async Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct)
    {
        Association(tenantId);
        if (target.AudienceType == "ACCOUNT") throw new ExternalDependencyUnavailableException(); // No tenant-account lookup contract.
        if (target.AudienceType == "COMPANY") throw new ExternalDependencyUnavailableException(); // No AA lookup by ID proves Company usable.
        var path = target.AudienceType switch
        {
            "MEMBERSHIP_TIER" => $"api/association/tenants/{tenantId:D}/membership-tiers/{target.AudienceId:D}",
            "ORGANIZATION_UNIT" => $"api/association/tenants/{tenantId:D}/units/{target.AudienceId:D}",
            _ => throw new ArgumentException("Unsupported audience.")
        };
        using var json = await GetAsync(path, ct);
        if (json is null) return false;
        try
        {
            var root = json.RootElement;
            var idField = target.AudienceType == "MEMBERSHIP_TIER" ? "tierId" : "organizationUnitId";
            if (root.GetProperty("tenantId").GetGuid() != tenantId || root.GetProperty(idField).GetGuid() != target.AudienceId)
                throw new ExternalDependencyUnavailableException();
            return root.GetProperty("status").GetString() == "ACTIVE";
        }
        catch (Exception e) when (Invalid(e)) { throw new ExternalDependencyUnavailableException(); }
    }
    public async Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct)
    {
        Association(tenantId);
        // Voting feature gate remains unavailable until an authoritative Platform contract is agreed.
        if (request.OrganizationUnitIds?.Count > 0) throw new ExternalDependencyUnavailableException();
        var members = await MembersAsync($"api/association/tenants/{tenantId:D}/memberships?status=ACTIVE&", ct);
        if (members.Any(x => x.Tenant != tenantId || x.Status != "ACTIVE")) throw new ExternalDependencyUnavailableException();
        return members.Where(x => request.MembershipTierIds is null || request.MembershipTierIds.Count == 0 || request.MembershipTierIds.Contains(x.Tier)).Select(x => x.Id).ToArray();
    }
    private void Association(Guid tenant)
    {
        if (actor.Role != "ASSOCIATION_ADMIN" || actor.TenantId != tenant) throw new ForbiddenException();
        // Existing Company Association API is AA-only. Delegated staff must not be impersonated.
    }
    private async Task<(bool Usable, IReadOnlyList<Membership> Members)> OwnedAsync(Guid account, Guid company, CancellationToken ct)
    {
        if (actor.AccountId != account || actor.Role != "BUSINESS_OWNER" || actor.CompanyId != company) throw new ForbiddenException();
        using var profile = await GetAsync($"api/companies/{company:D}", ct);
        if (profile is null) throw new ForbiddenException();
        try
        {
            var data = profile.RootElement.GetProperty("company");
            if (data.GetProperty("companyId").GetGuid() != company) throw new ExternalDependencyUnavailableException();
            var usable = data.GetProperty("status").GetString() == "ACTIVE";
            var members = await MembersAsync($"api/companies/{company:D}/memberships?", ct);
            if (members.Any(x => x.Company != company)) throw new ExternalDependencyUnavailableException();
            return (usable, members);
        }
        catch (Exception e) when (Invalid(e)) { throw new ExternalDependencyUnavailableException(); }
    }
    private static Membership? One(IEnumerable<Membership> values)
    {
        var rows = values.ToArray();
        if (rows.Length > 1) throw new ExternalDependencyUnavailableException();
        return rows.SingleOrDefault();
    }
    private async Task<IReadOnlyList<Membership>> MembersAsync(string path, CancellationToken ct)
    {
        var rows = new List<Membership>(); int? total = null;
        for (var page = 1; page <= 100; page++)
        {
            using var json = await GetAsync(path + $"page={page}&pageSize=100", ct);
            if (json is null) throw new ExternalDependencyUnavailableException();
            try
            {
                var root = json.RootElement;
                var count = root.GetProperty("total").GetInt32();
                if (count < 0 || count > 10000 || total is not null && total != count
                    || root.GetProperty("page").GetInt32() != page || root.GetProperty("pageSize").GetInt32() != 100)
                    throw new ExternalDependencyUnavailableException();
                total = count;
                var items = root.GetProperty("items");
                if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 100) throw new ExternalDependencyUnavailableException();
                foreach (var x in items.EnumerateArray())
                {
                    var m = new Membership(x.GetProperty("membershipId").GetGuid(), x.GetProperty("tenantId").GetGuid(),
                        x.GetProperty("companyId").GetGuid(), x.GetProperty("tierId").GetGuid(), x.GetProperty("status").GetString()!);
                    if (m.Id == Guid.Empty || m.Tenant == Guid.Empty || m.Company == Guid.Empty || m.Tier == Guid.Empty
                        || m.Status is not ("PENDING_FEE" or "ACTIVE" or "SUSPENDED" or "EXPIRED" or "CANCELLED") || rows.Any(y => y.Id == m.Id))
                        throw new ExternalDependencyUnavailableException();
                    rows.Add(m);
                }
                if (rows.Count == total) return rows;
                if (rows.Count > total || items.GetArrayLength() != 100) throw new ExternalDependencyUnavailableException();
            }
            catch (Exception e) when (Invalid(e)) { throw new ExternalDependencyUnavailableException(); }
        }
        throw new ExternalDependencyUnavailableException();
    }
    private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct)
    {
        var header = accessor.HttpContext?.Request.Headers.Authorization;
        if (header is null || header.Value.Count != 1 || !AuthenticationHeaderValue.TryParse(header.Value[0], out var auth)
            || auth.Scheme != "Bearer" || string.IsNullOrWhiteSpace(auth.Parameter)) throw new UnauthenticatedException();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(CommunityHttp.Endpoint(config, environment, "CompanyMembership"), path));
        request.Headers.Authorization = auth;
        request.Headers.Add("X-Correlation-Id", CommunityHttp.Correlation(accessor));
        return await CommunityHttp.JsonAsync(http, request, ct, missing: true);
    }
    private static bool Invalid(Exception e) => e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException;
}
