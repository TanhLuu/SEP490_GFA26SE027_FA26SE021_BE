using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence.Stores;
using BizConnect.Report5;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests;

/// <summary>
/// BUSINESS_OWNER carries only the Company app access permission. The legacy staff reads are removed by the
/// seeder, and the mobile app's access discovery still recognises the owner in their Company.
/// </summary>
public sealed class BusinessOwnerAccessTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private static readonly string[] LegacyReads = ["iam.permissions.read", "iam.roles.read", "iam.role_assignments.read"];

    [Fact(DisplayName = "IT-IAM-008: Business owner keeps only Company app access and the mobile access discovery still resolves the Company")]
    public async Task IT_IAM_008_BusinessOwnerHasOnlyCompanyAppAccess()
    {
        Guid ownerRoleId;
        await using (var db = fixture.Open())
        {
            var seeder = new AuthorizationSeeder(db, TimeProvider.System);
            await seeder.SeedAsync();
            var owner = await db.Roles.SingleAsync(r => r.Code == "BUSINESS_OWNER");
            ownerRoleId = owner.RoleId;

            // A database seeded before this change: the owner holds the three staff reads instead.
            db.RolePermissions.RemoveRange(await db.RolePermissions.Where(rp => rp.RoleId == owner.RoleId).ToArrayAsync());
            foreach (var code in LegacyReads)
                db.RolePermissions.Add(new RolePermission { RoleId = owner.RoleId, PermissionId = (await db.Permissions.SingleAsync(p => p.Code == code)).PermissionId, GrantedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();

            await seeder.SeedAsync();
            await seeder.SeedAsync(); // replaying changes nothing
            var granted = await (from rp in db.RolePermissions join p in db.Permissions on rp.PermissionId equals p.PermissionId
                                 where rp.RoleId == owner.RoleId select p.Code).ToArrayAsync();
            Assert.Equal(IamAuthorizationCatalog.CompanyAppAccess, Assert.Single(granted));
            Assert.False(await (from rp in db.RolePermissions join r in db.Roles on rp.RoleId equals r.RoleId join p in db.Permissions on rp.PermissionId equals p.PermissionId
                                where p.Code == IamAuthorizationCatalog.CompanyAppAccess && r.Code != "BUSINESS_OWNER" select rp).AnyAsync());
        }

        // What the mobile app does after signing in: PLATFORM check, then Company discovery.
        await using var api = fixture.Api();
        using var client = api.CreateClient();
        var company = Guid.NewGuid();
        var token = await SignInOwner(api, client, ownerRoleId, company);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        using (var platform = await client.GetAsync("/api/accounts/me/permissions?scopeType=PLATFORM"))
        {
            Assert.Equal(HttpStatusCode.OK, platform.StatusCode);
            using var body = JsonDocument.Parse(await platform.Content.ReadAsStringAsync());
            Assert.Equal(0, body.RootElement.GetProperty("roles").GetArrayLength());
        }
        using (var access = await client.GetAsync("/api/accounts/me/company-access"))
        {
            Assert.Equal(HttpStatusCode.OK, access.StatusCode);
            using var body = JsonDocument.Parse(await access.Content.ReadAsStringAsync());
            var root = body.RootElement;
            Assert.Equal("COMPANY", root.GetProperty("scopeType").GetString());
            Assert.Equal(company, root.GetProperty("scopeId").GetGuid());
            var role = Assert.Single(root.GetProperty("roles").EnumerateArray());
            Assert.Equal("BUSINESS_OWNER", role.GetProperty("code").GetString());
            Assert.Equal("SYSTEM", role.GetProperty("type").GetString());
            Assert.Equal(IamAuthorizationCatalog.CompanyAppAccess, Assert.Single(root.GetProperty("permissions").EnumerateArray()).GetString());
        }
        // The staff catalogue is no longer readable by a business.
        using var catalogue = await client.GetAsync($"/api/permissions?scopeType=COMPANY&scopeId={company}");
        Assert.Equal(HttpStatusCode.Forbidden, catalogue.StatusCode);
    }

    private async Task<string> SignInOwner(Report5Api api, HttpClient client, Guid ownerRoleId, Guid company)
    {
        using var scope = api.Services.CreateScope();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var now = DateTimeOffset.UtcNow;
        var account = new Account { AccountId = Guid.NewGuid(), Email = Guid.NewGuid().ToString("N") + "@example.test", DisplayName = "Business owner fixture", Status = AccountStatus.ACTIVE, CreationSource = AccountCreationSource.SELF_REGISTRATION, EmailVerifiedAt = now, CreatedAt = now, UpdatedAt = now, StatusChangedAt = now };
        const string password = "Report5Fixture!9327";
        await using (var db = fixture.Open())
        {
            db.AddRange(account, new PasswordCredential { AccountId = account.AccountId, PasswordHash = passwords.HashPassword(password), Algorithm = passwords.Algorithm, PasswordChangedAt = now },
                new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new AccountRoleAssignment { AssignmentId = Guid.NewGuid(), AccountId = account.AccountId, RoleId = ownerRoleId, TargetScopeType = ScopeType.COMPANY, TargetScopeId = company,
                    Status = RoleAssignmentStatus.ACTIVE, GrantSourceType = RoleGrantSourceType.DOMAIN_EVENT, EffectiveFrom = now.AddMinutes(-1), CreatedAt = now });
            await db.SaveChangesAsync();
        }
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = account.Email, Password = password });
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Login: {(int)response.StatusCode}");
        var pair = await response.Content.ReadFromJsonAsync<TokenPair>();
        Assert.NotNull(pair);
        return pair.AccessToken;
    }
}
