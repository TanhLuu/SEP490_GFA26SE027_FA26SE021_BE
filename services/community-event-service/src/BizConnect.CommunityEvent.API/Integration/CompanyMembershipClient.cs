using System.Net.Http.Headers;
using System.Text.Json;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.Contracts.Company.V1;
using BizConnect.Contracts.Iam.V1;
using Grpc.Core;
using Grpc.Net.Client;

namespace BizConnect.CommunityEvent.API.Integration;

// Uses existing owner/association HTTP contracts with the original IAM bearer; no sibling database access.
public sealed class CompanyMembershipClient(HttpClient http, IHttpContextAccessor accessor, IConfiguration config,
    IHostEnvironment environment, ICurrentActor actor, CommunityPrivateClient privateClient) : IEventParticipantBoundary, IContentMembershipBoundary,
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

        try
        {
            var (endpoint, token) = privateClient.GetGrpcContext(tenantId, "company-membership-service");
            using var channel = GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var grpcClient = new CompanyMembershipContextService.CompanyMembershipContextServiceClient(channel);
            var headers = new Metadata { { "Authorization", $"Bearer {token}" } };

            var res = await grpcClient.GetMembershipContextAsync(new GetMembershipContextRequest
            {
                TenantId = tenantId.ToString("D"),
                CompanyId = companyId.Value.ToString("D")
            }, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);

            if (Guid.Parse(res.TenantId) != tenantId || Guid.Parse(res.CompanyId) != companyId.Value)
                throw new ExternalDependencyUnavailableException();

            Guid? resMemberId = string.IsNullOrWhiteSpace(res.MembershipId) ? null : Guid.Parse(res.MembershipId);
            if (resMemberId != member?.Id) throw new ExternalDependencyUnavailableException();

            var active = usable && res.CompanyUsable && res.ActiveMembership;
            return new(tenantId, accountId, companyId, usable && res.CompanyUsable, active,
                Ids(res.MembershipTierIds,1000),
                Ids(res.OrganizationUnitIds,1000));
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            // Fallback to REST
            using var json = await privateClient.ReadAsync(tenantId, "company-membership-service", $"api/internal/community/tenants/{tenantId:D}/companies/{companyId:D}/membership-context", null, ct);
            try
            {
                var data = json.RootElement;
                if (data.GetProperty("tenantId").GetGuid() != tenantId || data.GetProperty("companyId").GetGuid() != companyId
                    || (data.GetProperty("membershipId").ValueKind == JsonValueKind.Null ? (Guid?)null : data.GetProperty("membershipId").GetGuid()) != member?.Id)
                    throw new ExternalDependencyUnavailableException();
                var active = usable && data.GetProperty("companyUsable").GetBoolean() && data.GetProperty("activeMembership").GetBoolean();
                return new(tenantId, accountId, companyId, usable && data.GetProperty("companyUsable").GetBoolean(), active,
                    Ids(data.GetProperty("membershipTierIds"), 1000), Ids(data.GetProperty("organizationUnitIds"), 1000));
            }
            catch (Exception e) when (Invalid(e)) { throw new ExternalDependencyUnavailableException(); }
        }
        catch (RpcException) { throw new ExternalDependencyUnavailableException(); }
    }
    async Task<VotingMembershipIdentity?> IVotingMembershipResolver.ResolveAsync(Guid tenantId, Guid accountId, Guid companyId, CancellationToken ct)
    {
        var (usable, memberships) = await OwnedAsync(accountId, companyId, ct);
        var member = One(memberships.Where(x => x.Tenant == tenantId));
        // Eligibility is frozen at OPEN. Do not re-evaluate membership status here.
        return usable && member is not null ? new(tenantId, accountId, companyId, member.Id) : null;
    }
    public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) => ValidateAudiencesAsync(tenantId, [target], ct);
    public async Task<bool> ValidateAudiencesAsync(Guid tenantId, IReadOnlyList<AudienceTarget> targets, CancellationToken ct)
    {
        if (targets.Count == 0) return true;
        if (targets.Count > 200 || targets.Any(x => x.AudienceId == Guid.Empty || x.AudienceType is not ("ACCOUNT" or "COMPANY" or "MEMBERSHIP_TIER" or "ORGANIZATION_UNIT"))) throw new ArgumentException("Invalid targets.");
        var accountIds = targets.Where(x => x.AudienceType == "ACCOUNT").Select(x => x.AudienceId).Distinct().ToArray();
        var companyTargets = targets.Where(x => x.AudienceType != "ACCOUNT").Select(x => (Type: x.AudienceType, Id: x.AudienceId)).Distinct().ToList();
        foreach (var accountTargets in accountIds.Chunk(100))
        {
            var passedGrpc = false;
            try
            {
                var (endpoint, token) = privateClient.GetGrpcContext(tenantId, "iam-service");
                using var channel = GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
                var grpcClient = new IamAccountService.IamAccountServiceClient(channel);
                var headers = new Metadata { { "Authorization", $"Bearer {token}" } };

                var req = new ValidateAccountTargetsRequest { TenantId = tenantId.ToString("D") };
                req.AccountIds.AddRange(accountTargets.Select(x => x.ToString("D")));
                var res = await grpcClient.ValidateAccountTargetsAsync(req, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);

                if (res.Targets.Count != accountTargets.Length)
                    throw new ExternalDependencyUnavailableException();

                var seen = new HashSet<Guid>();
                foreach (var x in res.Targets)
                {
                    var id = Guid.Parse(x.AccountId);
                    if (Guid.Parse(x.TenantId) != tenantId || !accountTargets.Contains(id) || !seen.Add(id))
                        throw new ExternalDependencyUnavailableException();
                    if (!x.IsUsable) return false;
                    if (x.TenantScoped) continue;
                    if (string.IsNullOrWhiteSpace(x.CompanyId)) return false;
                    var company = Guid.Parse(x.CompanyId);
                    if (company == Guid.Empty) throw new ExternalDependencyUnavailableException();
                    companyTargets.Add(("COMPANY", company));
                }
                passedGrpc = true;
            }
            catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
                // Fallback to REST
            }
        catch (RpcException) { throw new ExternalDependencyUnavailableException(); }

            if (!passedGrpc)
            {
                using var json = await privateClient.ReadAsync(tenantId, "iam-service", $"api/internal/community/tenants/{tenantId:D}/account-targets/validate", accountTargets, ct);
                try
                {
                    var data = json.RootElement;
                    if (data.GetProperty("tenantId").GetGuid() != tenantId) throw new ExternalDependencyUnavailableException();
                    var accounts = data.GetProperty("accounts");
                    if (accounts.GetArrayLength() != accountTargets.Length) throw new ExternalDependencyUnavailableException();
                    var seen = new HashSet<Guid>();
                    foreach (var x in accounts.EnumerateArray())
                    {
                        var id = x.GetProperty("accountId").GetGuid();
                        if (x.GetProperty("tenantId").GetGuid() != tenantId || !accountTargets.Contains(id) || !seen.Add(id)) throw new ExternalDependencyUnavailableException();
                        if (!x.GetProperty("isUsable").GetBoolean()) return false;
                        if (x.GetProperty("tenantScoped").GetBoolean()) continue;
                        if (x.GetProperty("companyId").ValueKind == JsonValueKind.Null) return false;
                        var company = x.GetProperty("companyId").GetGuid(); if (company == Guid.Empty) throw new ExternalDependencyUnavailableException();
                        companyTargets.Add(("COMPANY", company));
                    }
                }
                catch (Exception e) when (Invalid(e)) { throw new ExternalDependencyUnavailableException(); }
            }
        }
        foreach (var chunk in companyTargets.Distinct().Chunk(100))
        {
            var passedGrpc = false;
            try
            {
                var (endpoint, token) = privateClient.GetGrpcContext(tenantId, "company-membership-service");
                using var channel = GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
                var grpcClient = new CompanyMembershipContextService.CompanyMembershipContextServiceClient(channel);
                var headers = new Metadata { { "Authorization", $"Bearer {token}" } };

                var req = new ValidateMembershipTargetsRequest { TenantId = tenantId.ToString("D") };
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
                    if (!chunk.Contains(key) || !seen.Add(key)) throw new ExternalDependencyUnavailableException();
                    if (!item.IsValid) return false;
                }
                passedGrpc = true;
            }
            catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
            {
                // Fallback to REST
            }
        catch (RpcException) { throw new ExternalDependencyUnavailableException(); }

            if (!passedGrpc)
            {
                using var json = await privateClient.ReadAsync(tenantId, "company-membership-service", $"api/internal/community/tenants/{tenantId:D}/targets/validate", chunk.Select(x => new { type = x.Type, id = x.Id }).ToArray(), ct);
                try
                {
                    var data = json.RootElement;
                    if (data.GetProperty("tenantId").GetGuid() != tenantId) throw new ExternalDependencyUnavailableException();
                    var results = data.GetProperty("targets"); if (results.GetArrayLength() != chunk.Length) throw new ExternalDependencyUnavailableException();
                    var seen = new HashSet<(string, Guid)>();
                    foreach (var item in results.EnumerateArray())
                    {
                        var key = (item.GetProperty("type").GetString()!, item.GetProperty("id").GetGuid());
                        if (!chunk.Contains(key) || !seen.Add(key)) throw new ExternalDependencyUnavailableException();
                        if (!item.GetProperty("isValid").GetBoolean()) return false;
                    }
                }
                catch (Exception e) when (Invalid(e)) { throw new ExternalDependencyUnavailableException(); }
            }
        }
        return true;
    }
    public async Task<IReadOnlyList<Guid>> ResolveEligibleMembershipsAsync(Guid tenantId, VotingEligibilityRequest request, CancellationToken ct)
    {
        var copy = request.ValidatedCopy();

        try
        {
            var (endpoint, token) = privateClient.GetGrpcContext(tenantId, "company-membership-service");
            using var channel = GrpcChannel.ForAddress(endpoint, new GrpcChannelOptions { HttpClient = http, DisposeHttpClient = false, MaxReceiveMessageSize = (int)Math.Min(http.MaxResponseContentBufferSize, 1048576) });
            var grpcClient = new CompanyMembershipContextService.CompanyMembershipContextServiceClient(channel);
            var headers = new Metadata { { "Authorization", $"Bearer {token}" } };

            var req = new CheckVotingEligibilityRequest { TenantId = tenantId.ToString("D") };
            if (copy.MembershipTierIds is not null) req.MembershipTierIds.AddRange(copy.MembershipTierIds.Select(x => x.ToString("D")));
            if (copy.OrganizationUnitIds is not null) req.OrganizationUnitIds.AddRange(copy.OrganizationUnitIds.Select(x => x.ToString("D")));
            var res = await grpcClient.CheckVotingEligibilityAsync(req, headers, deadline: DateTime.UtcNow.Add(http.Timeout), cancellationToken: ct);

            if (Guid.Parse(res.TenantId) != tenantId) throw new ExternalDependencyUnavailableException();
            if (!res.CriteriaValid) throw new ArgumentException("Invalid eligibility criteria.");

            return Ids(res.MembershipIds,10000);
        }
        catch (RpcException transportError) when (transportError.StatusCode is StatusCode.Unavailable or StatusCode.DeadlineExceeded or StatusCode.Unimplemented)
        {
            // Fallback to REST
            using var json = await privateClient.ReadAsync(tenantId, "company-membership-service", $"api/internal/community/tenants/{tenantId:D}/voting-eligibility",
                new { membershipTierIds = copy.MembershipTierIds, organizationUnitIds = copy.OrganizationUnitIds }, ct, maxBytes: 524288);
            try
            {
                var data = json.RootElement;
                if (data.GetProperty("tenantId").GetGuid() != tenantId) throw new ExternalDependencyUnavailableException();
                if (!data.GetProperty("criteriaValid").GetBoolean()) throw new ArgumentException("Invalid eligibility criteria.");
                return Ids(data.GetProperty("membershipIds"), 10000);
            }
            catch (Exception e) when (Invalid(e)) { throw new ExternalDependencyUnavailableException(); }
        }
        catch (RpcException) { throw new ExternalDependencyUnavailableException(); }
    }
    private static Guid[] Ids(JsonElement data, int max)
    {
        if (data.ValueKind != JsonValueKind.Array || data.GetArrayLength() > max) throw new ExternalDependencyUnavailableException();
        var ids = data.EnumerateArray().Select(x => x.GetGuid()).ToArray();
        if (ids.Contains(Guid.Empty) || ids.Distinct().Count() != ids.Length) throw new ExternalDependencyUnavailableException();
        return ids;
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
    private static Guid[] Ids(IEnumerable<string> values,int max)
    {
        var rows=values.ToArray();
        if(rows.Length>max || rows.Any(x=>!Guid.TryParse(x,out var id) || id==Guid.Empty)) throw new ExternalDependencyUnavailableException();
        var ids=rows.Select(Guid.Parse).ToArray();
        if(ids.Distinct().Count()!=ids.Length) throw new ExternalDependencyUnavailableException();
        return ids;
    }
    private static bool Invalid(Exception e) => e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException;
}
