using BizConnect.CommunityEvent.Domain.ValueObjects;
using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Application.Features.Events;
using BizConnect.CommunityEvent.Application.Features.Voting;
using BizConnect.Contracts.Company.V1;
using Grpc.Core;
using Grpc.Net.Client;

namespace BizConnect.CommunityEvent.Infrastructure.External;
// Uses existing owner/association HTTP contracts with the original IAM bearer; no sibling database access.
public sealed class CompanyMembershipClient(HttpClient http, IHttpContextAccessor accessor, IConfiguration config, IHostEnvironment environment, ICurrentActor actor, CommunityPrivateClient privateClient) : IEventParticipantBoundary, IContentMembershipBoundary, IVotingEligibilityProvider, IVotingMembershipResolver
{
    // Package is null until the company picks one (a PENDING_FEE membership accepted by the association).
    private sealed record Membership(Guid Id, Guid Tenant, Guid Company, Guid? Package, string Status);
    public async Task<EventParticipantContext> ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
    {
        var(usable, memberships) = await OwnedAsync(accountId, companyId, ct);
        var membership = One(memberships.Where(x => x.Tenant == tenantId));
        using var json = await privateClient.ReadAsync(tenantId, "company-membership-service", $"api/internal/community/tenants/{tenantId:D}/companies/{companyId:D}/membership-context", null, ct);
        try
        {
            var data = json.RootElement;
            var id = data.GetProperty("membershipId");
            Guid? authoritativeId = id.ValueKind == JsonValueKind.Null ? null : id.GetGuid();
            if (data.GetProperty("tenantId").GetGuid() != tenantId || data.GetProperty("companyId").GetGuid() != companyId || authoritativeId != membership?.Id)
                throw new ExternalDependencyUnavailableException();
            var companyUsable = usable && data.GetProperty("companyUsable").GetBoolean();
            return new(tenantId, accountId, companyId, companyUsable, authoritativeId, companyUsable && data.GetProperty("activeMembership").GetBoolean());
        }
        catch (Exception error)when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    public async Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct)
    {
        if (companyId is null)
            return ContentReaderContext.AccountOnly(tenantId, accountId);
        var(usable, memberships) = await OwnedAsync(accountId, companyId.Value, ct);
        var member = One(memberships.Where(x => x.Tenant == tenantId));
        try
        {
            var(endpoint, token) = privateClient.GetGrpcContext(tenantId, "company-membership-service");
            using var channel = GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var grpcClient = new CompanyMembershipContextService.CompanyMembershipContextServiceClient(channel);
            var headers = new Metadata
            {
                {
                    "Authorization",
                    $"Bearer {token}"}
            };
            var res = await grpcClient.GetMembershipContextAsync(new GetMembershipContextRequest { TenantId = tenantId.ToString("D"), CompanyId = companyId.Value.ToString("D") }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            if (Guid.Parse(res.TenantId) != tenantId || Guid.Parse(res.CompanyId) != companyId.Value)
                throw new ExternalDependencyUnavailableException();
            Guid? resMemberId = string.IsNullOrWhiteSpace(res.MembershipId) ? null : Guid.Parse(res.MembershipId);
            if (resMemberId != member?.Id)
                throw new ExternalDependencyUnavailableException();
            var active = usable && res.CompanyUsable && res.ActiveMembership;
            return new(tenantId, accountId, companyId, usable && res.CompanyUsable, active, Ids(res.MembershipPackageIds, 1000));
        }
        catch (RpcException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    async Task<VotingMembershipIdentity?> IVotingMembershipResolver.ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
    {
        var(usable, memberships) = await OwnedAsync(accountId, companyId, ct);
        var member = One(memberships.Where(x => x.Tenant == tenantId));
        // Eligibility is frozen at OPEN. Do not re-evaluate membership status here.
        return usable && member is not null ? new(tenantId, accountId, companyId, member.Id) : null;
    }

    public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => ValidateAudiencesAsync(tenantId, [target], ct);
    public async Task<bool> ValidateAudiencesAsync(Guid tenantId, IReadOnlyList<AudienceTarget> targets, CancellationToken ct)
    {
        if (targets.Count == 0)
            return true;
        if (targets.Count > 200 || targets.Any(x => x.AudienceId == Guid.Empty || x.AudienceType != "MEMBERSHIP_PACKAGE"))
            throw new ArgumentException("Invalid targets.");
        var companyTargets = targets.Select(x => (Type: x.AudienceType, Id: x.AudienceId));
        foreach (var chunk in companyTargets.Distinct().Chunk(100))
        {
            try
            {
                var(endpoint, token) = privateClient.GetGrpcContext(tenantId, "company-membership-service");
                using var channel = GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
                var grpcClient = new CompanyMembershipContextService.CompanyMembershipContextServiceClient(channel);
                var headers = new Metadata
                {
                    {
                        "Authorization",
                        $"Bearer {token}"}
                };
                var req = new ValidateMembershipTargetsRequest
                {
                    TenantId = tenantId.ToString("D")
                };
                foreach (var item in chunk)
                {
                    req.Targets.Add(new TypedTargetItem { Type = item.Type, Id = item.Id.ToString("D") });
                }

                var res = await grpcClient.ValidateMembershipTargetsAsync(req, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
                if (Guid.Parse(res.TenantId) != tenantId || res.Targets.Count != chunk.Length)
                    throw new ExternalDependencyUnavailableException();
                var seen = new HashSet<(string, Guid)>();
                foreach (var item in res.Targets)
                {
                    var key = (item.Type, Guid.Parse(item.Id));
                    if (!chunk.Contains(key) || !seen.Add(key))
                        throw new ExternalDependencyUnavailableException();
                    if (!item.IsValid)
                        return false;
                }
            }
            catch (RpcException)
            {
                throw new ExternalDependencyUnavailableException();
            }
        }

        return true;
    }

    public async Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct)
    {
        try
        {
            // Also runs from the lifecycle sweep, which has no signed-in user.
            var(endpoint, token) = privateClient.GetVotingEligibilityContext(tenantId);
            using var channel = GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var grpcClient = new CompanyMembershipContextService.CompanyMembershipContextServiceClient(channel);
            var headers = new Metadata
            {
                {
                    "Authorization",
                    $"Bearer {token}"}
            };
            var req = new CheckVotingEligibilityRequest
            {
                TenantId = tenantId.ToString("D")
            };
            var res = await grpcClient.CheckVotingEligibilityAsync(req, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);
            if (Guid.Parse(res.TenantId) != tenantId)
                throw new ExternalDependencyUnavailableException();
            if (!res.CriteriaValid)
                throw new ArgumentException("Invalid eligibility criteria.");
            return EligibilityIds(res.MembershipIds);
        }
        catch (RpcException error) when (error.StatusCode == StatusCode.Unavailable &&
            string.Equals(error.Status.Detail, VotingEligibilityCapacityExceededException.ErrorCode, StringComparison.Ordinal))
        {
            throw new VotingEligibilityCapacityExceededException();
        }
        catch (RpcException)
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    private static Guid[] EligibilityIds(IEnumerable<string> values)
    {
        var rows = values.ToArray();
        if (rows.Length > 10000)
            throw new VotingEligibilityCapacityExceededException();
        if (rows.Any(x => !Guid.TryParse(x, out var id) || id == Guid.Empty))
            throw new ExternalDependencyUnavailableException();
        var ids = rows.Select(Guid.Parse).ToArray();
        if (ids.Distinct().Count() != ids.Length)
            throw new ExternalDependencyUnavailableException();
        return ids;
    }

    private static Guid[] Ids(JsonElement data, int max)
    {
        if (data.ValueKind != JsonValueKind.Array || data.GetArrayLength() > max)
            throw new ExternalDependencyUnavailableException();
        var ids = data.EnumerateArray().Select(x => x.GetGuid()).ToArray();
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new ExternalDependencyUnavailableException();
        return ids;
    }

    private async Task<(bool Usable, IReadOnlyList<Membership> Members)> OwnedAsync(Guid account, Guid company, CancellationToken ct)
    {
        if (actor.AccountId != account || actor.Role != "BUSINESS_OWNER" || actor.CompanyId != company)
            throw new ForbiddenException();
        using var profile = await GetAsync($"api/companies/{company:D}", ct);
        if (profile is null)
            throw new ForbiddenException();
        try
        {
            var data = profile.RootElement.GetProperty("company");
            if (data.GetProperty("companyId").GetGuid() != company)
                throw new ExternalDependencyUnavailableException();
            var usable = data.GetProperty("status").GetString() == "ACTIVE";
            var members = await MembersAsync($"api/companies/{company:D}/memberships?", ct);
            if (members.Any(x => x.Company != company))
                throw new ExternalDependencyUnavailableException();
            return (usable, members);
        }
        catch (Exception e)when (Invalid(e))
        {
            throw new ExternalDependencyUnavailableException();
        }
    }

    private static Membership? One(IEnumerable<Membership> values)
    {
        var rows = values.ToArray();
        if (rows.Length > 1)
            throw new ExternalDependencyUnavailableException();
        return rows.SingleOrDefault();
    }

    private async Task<IReadOnlyList<Membership>> MembersAsync(string path, CancellationToken ct)
    {
        var rows = new List<Membership>();
        int? total = null;
        for (var page = 1; page <= 100; page++)
        {
            using var json = await GetAsync(path + $"page={page}&pageSize=100", ct);
            if (json is null)
                throw new ExternalDependencyUnavailableException();
            try
            {
                var root = json.RootElement;
                var count = root.GetProperty("total").GetInt32();
                if (count < 0 || count > 10000 || total is not null && total != count || root.GetProperty("page").GetInt32() != page || root.GetProperty("pageSize").GetInt32() != 100)
                    throw new ExternalDependencyUnavailableException();
                total = count;
                var items = root.GetProperty("items");
                if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > 100)
                    throw new ExternalDependencyUnavailableException();
                foreach (var x in items.EnumerateArray())
                {
                    var m = new Membership(x.GetProperty("membershipId").GetGuid(), x.GetProperty("tenantId").GetGuid(), x.GetProperty("companyId").GetGuid(), x.GetProperty("packageId").ValueKind == JsonValueKind.Null ? null : x.GetProperty("packageId").GetGuid(), x.GetProperty("status").GetString()!);
                    if (m.Id == Guid.Empty || m.Tenant == Guid.Empty || m.Company == Guid.Empty || m.Package == Guid.Empty || m.Status is not ("PENDING_FEE" or "ACTIVE" or "SUSPENDED" or "EXPIRED" or "CANCELLED") || rows.Any(y => y.Id == m.Id))
                        throw new ExternalDependencyUnavailableException();
                    rows.Add(m);
                }

                if (rows.Count == total)
                    return rows;
                if (rows.Count > total || items.GetArrayLength() != 100)
                    throw new ExternalDependencyUnavailableException();
            }
            catch (Exception e)when (Invalid(e))
            {
                throw new ExternalDependencyUnavailableException();
            }
        }

        throw new ExternalDependencyUnavailableException();
    }

    private async Task<JsonDocument?> GetAsync(string path, CancellationToken ct)
    {
        var header = accessor.HttpContext?.Request.Headers.Authorization;
        if (header is null || header.Value.Count != 1 || !AuthenticationHeaderValue.TryParse(header.Value[0], out var auth) || auth.Scheme != "Bearer" || string.IsNullOrWhiteSpace(auth.Parameter))
            throw new UnauthenticatedException();
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(CommunityHttp.Endpoint(config, environment, "CompanyMembership"), path));
        request.Headers.Authorization = auth;
        request.Headers.Add("X-Correlation-Id", CommunityHttp.Correlation(accessor));
        return await CommunityHttp.JsonAsync(http, request, ct, missing: true);
    }

    private static Guid[] Ids(IEnumerable<string> values, int max)
    {
        var rows = values.ToArray();
        if (rows.Length > max || rows.Any(x => !Guid.TryParse(x, out var id) || id == Guid.Empty))
            throw new ExternalDependencyUnavailableException();
        var ids = rows.Select(Guid.Parse).ToArray();
        if (ids.Distinct().Count() != ids.Length)
            throw new ExternalDependencyUnavailableException();
        return ids;
    }

    private static bool Invalid(Exception e) => e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException;
}
