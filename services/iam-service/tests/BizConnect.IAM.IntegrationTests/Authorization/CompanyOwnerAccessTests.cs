using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Integration;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Authorization;

public sealed class CompanyOwnerAccessTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private static AccountApiFactory Host(PostgresFixture fixture, RSA key) => new(fixture, authorizationSeed: true, settings:
        new Dictionary<string, string> { ["CompanyServiceAuthentication:Issuer"] = "https://company.machine.test",
            ["CompanyServiceAuthentication:KeyId"] = "company-machine-tests", ["CompanyServiceAuthentication:PublicKeyPem"] = key.ExportSubjectPublicKeyInfoPem() });
    private static async Task<Guid> Account(AccountApiFactory api)
    {
        using var client = api.CreateClient(); var email = $"{Guid.NewGuid():N}@example.test";
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password = "OwnerIntegrationPass42!", displayName = "Owner Applicant" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/verify-email",
            new { token = api.Sender.LastToken(email, AccountActionTokenPurpose.EMAIL_VERIFICATION) })).StatusCode);
        return body.GetProperty("accountId").GetGuid();
    }
    private static string Token(RSA key, Guid company, string audience = "iam-service", string scope = "iam.company-owner.manage", string service = "company-membership-service", bool lookup = false)
    {
        var now = DateTime.UtcNow;
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("https://company.machine.test", audience,
            [new("sub", service), new("service", service), new("scope", scope), new(lookup ? "tenant_id" : "company_id", company.ToString()),
                new("jti", Guid.NewGuid().ToString()), new("iat", new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)],
            now, now.AddMinutes(2), new(new RsaSecurityKey(key) { KeyId = "company-machine-tests" }, SecurityAlgorithms.RsaSha256)));
    }
    private static Task<HttpResponseMessage> Send(HttpClient client, Guid account, Guid company, long version, Guid? id = null) =>
        client.PostAsJsonAsync("/api/internal/company/owner-access", new CompanyOwnerAccessCommand(id ?? Guid.NewGuid(), account, company, version, "ACTIVATE"));

    [Fact]
    public async Task Trusted_approval_grants_canonical_owner_and_replays_cannot_resurrect_revoked_authority()
    {
        using var key = RSA.Create(2048); await using var api = Host(fixture, key);
        var account = await Account(api); var company = Guid.NewGuid(); var id = Guid.NewGuid();
        using var client = api.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, company));
        var response = await Send(client, account, company, 3, id);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = (await response.Content.ReadFromJsonAsync<CompanyOwnerAccessResult>())!;
        Assert.Equal("ACTIVE", result.State); Assert.False(result.AlreadyApplied); Assert.NotNull(result.AssignmentId);
        await using var db = fixture.CreateContext();
        var assignment = await db.AccountRoleAssignments.AsNoTracking().SingleAsync(x => x.AccountId == account);
        var role = await db.Roles.AsNoTracking().SingleAsync(x => x.RoleId == assignment.RoleId);
        Assert.Equal("BUSINESS_OWNER", role.Code); Assert.Equal(RoleType.SYSTEM, role.RoleType);
        Assert.Equal(ScopeType.COMPANY, assignment.TargetScopeType); Assert.Equal(company, assignment.TargetScopeId);
        Assert.Equal(id, assignment.GrantSourceId); Assert.Equal(RoleGrantSourceType.DOMAIN_EVENT, assignment.GrantSourceType);
        using var user = api.CreateClient();
        var email = await db.Accounts.Where(x => x.AccountId == account).Select(x => x.Email).SingleAsync();
        var login = await user.PostAsJsonAsync("/api/auth/login", new { email, password = "OwnerIntegrationPass42!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loginBody = await login.Content.ReadFromJsonAsync<JsonElement>();
        user.DefaultRequestHeaders.Authorization = new("Bearer", loginBody.GetProperty("accessToken").GetString());
        var discovered = await user.GetFromJsonAsync<JsonElement>("/api/accounts/me/company-access");
        Assert.Equal("COMPANY", discovered.GetProperty("scopeType").GetString());
        Assert.Equal(company, discovered.GetProperty("scopeId").GetGuid());
        Assert.Contains(discovered.GetProperty("roles").EnumerateArray(), r => r.GetProperty("code").GetString() == "BUSINESS_OWNER"
            && r.GetProperty("type").GetString() == "SYSTEM");
        var live = await user.GetFromJsonAsync<JsonElement>($"/api/accounts/me/permissions?scopeType=COMPANY&scopeId={company}");
        Assert.Contains(live.GetProperty("roles").EnumerateArray(), r => r.GetProperty("code").GetString() == "BUSINESS_OWNER");
        var foreignScope = await user.GetFromJsonAsync<JsonElement>($"/api/accounts/me/permissions?scopeType=COMPANY&scopeId={Guid.NewGuid()}");
        Assert.Empty(foreignScope.GetProperty("roles").EnumerateArray());
        var duplicate = (await (await Send(client, account, company, 3, id)).Content.ReadFromJsonAsync<CompanyOwnerAccessResult>())!;
        Assert.True(duplicate.AlreadyApplied); Assert.Equal(result.AssignmentId, duplicate.AssignmentId);
        var stale = (await (await Send(client, account, company, 1)).Content.ReadFromJsonAsync<CompanyOwnerAccessResult>())!;
        Assert.True(stale.AlreadyApplied); Assert.Equal(result.AssignmentId, stale.AssignmentId);
        Assert.Single(await db.AccountRoleAssignments.Where(x => x.AccountId == account).ToArrayAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, account, company, 4, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, Guid.NewGuid(), company, 4)).StatusCode);
        await using (var scope = api.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<ISystemRoleAssignmentService>().RevokeAsync(assignment.AssignmentId,
                RoleGrantSourceType.DOMAIN_EVENT, "TEST_AUTHORITY_REMOVED");
        var old = (await (await Send(client, account, company, 3, id)).Content.ReadFromJsonAsync<CompanyOwnerAccessResult>())!;
        Assert.Equal("INACTIVE", old.State); Assert.Null(old.AssignmentId);
        var newer = (await (await Send(client, account, company, 5)).Content.ReadFromJsonAsync<CompanyOwnerAccessResult>())!;
        Assert.Equal("INACTIVE", newer.State);
        Assert.Equal(HttpStatusCode.NoContent, (await user.GetAsync("/api/accounts/me/company-access")).StatusCode);
        Assert.Single(await db.AccountRoleAssignments.Where(x => x.AccountId == account).ToArrayAsync());
    }

    [Fact]
    public async Task Machine_boundary_rejects_other_services_keys_permissions_audiences_and_company_scope()
    {
        using var key = RSA.Create(2048); using var foreign = RSA.Create(2048); await using var api = Host(fixture, key);
        var account = await Account(api); var company = Guid.NewGuid(); using var client = api.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, account, company, 1)).StatusCode);
        foreach (var token in new[] { Token(foreign, company), Token(key, company, audience: "billing-payment-service"),
            Token(key, company, scope: "iam.tenant-access.manage"), Token(key, company, service: "platform-tenant-service") })
        {
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, account, company, 1)).StatusCode);
        }
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(client, account, company, 1)).StatusCode);
        await using var db = fixture.CreateContext(); Assert.False(await db.InboxMessages.AnyAsync(x => x.AggregateId == company));
    }

    [Fact]
    public async Task Missing_account_or_role_leaves_no_processed_inbox_and_same_command_can_recover()
    {
        using var key = RSA.Create(2048); await using var api = Host(fixture, key);
        var company = Guid.NewGuid(); var id = Guid.NewGuid(); using var client = api.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, company));
        Assert.Equal(HttpStatusCode.NotFound, (await Send(client, Guid.NewGuid(), company, 1, id)).StatusCode);
        await using var db = fixture.CreateContext();
        Assert.Equal(InboxMessageStatus.FAILED, (await db.InboxMessages.AsNoTracking().SingleAsync(x => x.EventId == id)).Status);
        var account = await Account(api);
        Assert.Equal(HttpStatusCode.Conflict, (await Send(client, account, company, 1, id)).StatusCode);
        id = Guid.NewGuid();
        await db.Roles.Where(x => x.Code == "BUSINESS_OWNER").ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, RoleStatus.INACTIVE));
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(client, account, company, 1, id)).StatusCode);
        Assert.Equal(InboxMessageStatus.FAILED, (await db.InboxMessages.AsNoTracking().SingleAsync(x => x.EventId == id)).Status);
        await db.Roles.Where(x => x.Code == "BUSINESS_OWNER").ExecuteUpdateAsync(set => set.SetProperty(x => x.Status, RoleStatus.ACTIVE));
        Assert.Equal(HttpStatusCode.OK, (await Send(client, account, company, 1, id)).StatusCode);
        Assert.Single(await db.AccountRoleAssignments.Where(x => x.AccountId == account).ToArrayAsync());
    }
    [Fact]
    public async Task Owner_lookup_is_bounded_tenant_signed_live_and_inaccessible_to_management_credentials()
    {
        using var key = RSA.Create(2048); await using var api = Host(fixture, key);
        var account = await Account(api); var company = Guid.NewGuid(); var tenant = Guid.NewGuid();
        using var client = api.CreateClient(); client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, company));
        Assert.Equal(HttpStatusCode.OK, (await Send(client, account, company, 1)).StatusCode);
        var input = new { tenantId = tenant, companyIds = new[] { company } }; var path = "/api/internal/company/owner-lookup";
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(path, input)).StatusCode);
        client.DefaultRequestHeaders.Authorization = new("Bearer", Token(key, tenant, scope: "iam.company-owner.lookup", lookup: true));
        var first = await client.PostAsJsonAsync(path, input); Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var owners = (await first.Content.ReadFromJsonAsync<BizConnect.IAM.Application.Integration.CompanyOwnerRecipient[]>())!;
        Assert.Equal(account, Assert.Single(owners).AccountId); Assert.Equal(company, owners[0].CompanyId);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync(path, new { tenantId = Guid.NewGuid(), companyIds = new[] { company } })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync(path, new { tenantId = tenant, companyIds = Enumerable.Range(0,101).Select(_ => Guid.NewGuid()).ToArray() })).StatusCode);
        Assert.Empty((await (await client.PostAsJsonAsync(path, new { tenantId = tenant, companyIds = new[] { Guid.NewGuid() } })).Content.ReadFromJsonAsync<BizConnect.IAM.Application.Integration.CompanyOwnerRecipient[]>())!);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Send(client, account, company, 2)).StatusCode);
        await using var db = fixture.CreateContext(); var grant = await db.AccountRoleAssignments.SingleAsync(x => x.AccountId == account);
        grant.Status = RoleAssignmentStatus.REVOKED; grant.RevokedAt = DateTimeOffset.UtcNow; await db.SaveChangesAsync();
        Assert.Empty((await (await client.PostAsJsonAsync(path, input)).Content.ReadFromJsonAsync<BizConnect.IAM.Application.Integration.CompanyOwnerRecipient[]>())!);
    }

}
