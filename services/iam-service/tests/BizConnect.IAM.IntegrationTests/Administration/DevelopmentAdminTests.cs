using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Services;
using BizConnect.IAM.IntegrationTests.Accounts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;

public sealed partial class AdministrationWorkflowTests
{
    [Fact]
    [Trait("Suite", "API")]
    public async Task Development_host_seeds_once_keeps_hash_only_requires_mfa_and_preserves_changed_password_on_restart()
    {
        using var demo = new AccountApiFactory(fixture, developmentAdminSeed: true);
        using var client = demo.CreateClient(); // Startup reuses the catalog even when AuthorizationSeed is disabled.
        await using var db = fixture.CreateContext();
        var account = await db.Accounts.AsNoTracking().SingleAsync();
        var credential = await db.PasswordCredentials.AsNoTracking().SingleAsync();
        var stamp = (await db.AccountSecurityStates.AsNoTracking().SingleAsync()).SecurityStamp;
        var assignment = await db.AccountRoleAssignments.AsNoTracking().SingleAsync();
        var role = await db.Roles.AsNoTracking().SingleAsync(r => r.RoleId == assignment.RoleId);
        Assert.Equal(DevelopmentSuperAdminSeeder.AccountId, account.AccountId);
        Assert.Equal(DevelopmentSuperAdminSeeder.Email, account.Email);
        Assert.Equal(DevelopmentSuperAdminSeeder.DisplayName, account.DisplayName);
        Assert.Equal(AccountCreationSource.BOOTSTRAP, account.CreationSource);
        Assert.Equal(AccountStatus.ACTIVE, account.Status);
        Assert.NotNull(account.EmailVerifiedAt);
        Assert.Equal("ASPNETCORE_IDENTITY_PBKDF2_V3", credential.Algorithm);
        using (var scope = demo.Services.CreateScope())
        {
            Assert.Equal(PasswordVerification.Success, scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Verify(credential.PasswordHash, "Admin@123"));
            Assert.Throws<IamException>(() => scope.ServiceProvider.GetRequiredService<PasswordPolicy>().Validate("Admin@123"));
        }
        Assert.Equal("SUPER_ADMIN", role.Code);
        Assert.Equal(RoleType.SYSTEM, role.RoleType);
        Assert.Equal(ScopeType.PLATFORM, assignment.TargetScopeType);
        Assert.Null(assignment.TargetScopeId);
        Assert.Equal(RoleGrantSourceType.BOOTSTRAP, assignment.GrantSourceType);
        Assert.NotNull(assignment.GrantSourceId);
        Assert.Equal(RoleAssignmentStatus.ACTIVE, assignment.Status);
        Assert.Empty(await db.AccountActionTokens.ToListAsync());
        Assert.Empty(await db.MfaFactors.ToListAsync());
        var events = await db.OutboxMessages.CountAsync();
        using (var restart = new AccountApiFactory(fixture, developmentAdminSeed: true))
        {
            using var restarted = restart.CreateClient();
            Assert.Equal(1, await db.Accounts.CountAsync());
            Assert.Equal(1, await db.AccountRoleAssignments.CountAsync());
            Assert.Equal(credential.PasswordHash, (await db.PasswordCredentials.AsNoTracking().SingleAsync()).PasswordHash);
            Assert.Equal(stamp, (await db.AccountSecurityStates.AsNoTracking().SingleAsync()).SecurityStamp);
            Assert.Equal(events, await db.OutboxMessages.CountAsync());
        }
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = "Admin@123" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var challenge = (await login.Content.ReadFromJsonAsync<MfaChallengeResult>())!;
        Assert.Equal("MFA_ENROLLMENT_REQUIRED", challenge.AuthenticationStatus);
        client.DefaultRequestHeaders.Authorization = new("Bearer", challenge.MfaChallengeToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/accounts")).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        using var setupResponse = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/setup", new { challengeToken = challenge.MfaChallengeToken });
        Assert.Equal(HttpStatusCode.OK, setupResponse.StatusCode);
        var setup = (await setupResponse.Content.ReadFromJsonAsync<MfaSetupResult>())!;
        var code = new Totp(Base32Encoding.ToBytes(setup.ManualKey)).ComputeTotp(demo.Clock.GetUtcNow().UtcDateTime);
        using var complete = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm", new { challengeToken = challenge.MfaChallengeToken, setup.FactorId, code });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var enrollment = (await complete.Content.ReadFromJsonAsync<MfaEnrollmentResult>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", enrollment.Tokens.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/accounts")).StatusCode);
        const string changed = "ChangedDevelopment42!";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/accounts/me/change-password", new { currentPassword = "Admin@123", newPassword = changed })).StatusCode);
        var changedCredential = await db.PasswordCredentials.AsNoTracking().SingleAsync();
        var changedState = await db.AccountSecurityStates.AsNoTracking().SingleAsync();
        Assert.NotEqual(credential.PasswordHash, changedCredential.PasswordHash);
        Assert.NotEqual(stamp, changedState.SecurityStamp);
        using (var restart = new AccountApiFactory(fixture, developmentAdminSeed: true))
        {
            using var restarted = restart.CreateClient();
            Assert.Equal(changedCredential.PasswordHash, (await db.PasswordCredentials.AsNoTracking().SingleAsync()).PasswordHash);
            Assert.Equal(changedState.SecurityStamp, (await db.AccountSecurityStates.AsNoTracking().SingleAsync()).SecurityStamp);
            Assert.Equal(1, await db.Accounts.CountAsync());
            Assert.Equal(1, await db.AccountRoleAssignments.CountAsync());
            using var relogin = await restarted.PostAsJsonAsync("/api/auth/login", new { email = account.Email, password = changed });
            Assert.Equal(HttpStatusCode.OK, relogin.StatusCode);
            Assert.Equal("MFA_REQUIRED", (await relogin.Content.ReadFromJsonAsync<MfaChallengeResult>())!.AuthenticationStatus);
        }
        var persisted = JsonSerializer.Serialize(new { account, credential, assignment, events = await db.OutboxMessages.ToListAsync() });
        Assert.DoesNotContain("Admin@123", persisted);
        Assert.All(demo.Logs.Entries, entry => Assert.DoesNotContain("Admin@123", entry));
    }

    private sealed class SeedEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "SeedIsolationTest";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private Task<bool> DevelopmentSeed(string environment, bool enabled = true) => Service(sp =>
        ActivatorUtilities.CreateInstance<DevelopmentSuperAdminSeeder>(sp, new SeedEnvironment(environment),
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            { ["DevelopmentSuperAdmin:Enabled"] = enabled.ToString() }).Build()).RunAsync());

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Development_seed_rejects_email_adoption_and_never_runs_in_other_environments()
    {
        foreach (var environment in new[] { "Production", "Staging", "Testing" })
            Assert.False(await DevelopmentSeed(environment)); // Enabled=true still cannot cross environment guard.
        Assert.False(await DevelopmentSeed("Development", enabled: false));
        await using var db = fixture.CreateContext();
        Assert.Equal(0, await db.Accounts.CountAsync());
        var ordinary = await Account(DevelopmentSuperAdminSeeder.Email);
        var hash = (await db.PasswordCredentials.AsNoTracking().SingleAsync()).PasswordHash;
        await Assert.ThrowsAsync<InvalidOperationException>(() => DevelopmentSeed("Development"));
        var existing = await db.Accounts.SingleAsync();
        existing.CreationSource = AccountCreationSource.BOOTSTRAP; await db.SaveChangesAsync();
        // A real bootstrap with the same email is still not this development seed identity.
        await Assert.ThrowsAsync<InvalidOperationException>(() => DevelopmentSeed("Development"));
        Assert.Equal(ordinary.AccountId, existing.AccountId);
        Assert.Equal(hash, (await db.PasswordCredentials.AsNoTracking().SingleAsync()).PasswordHash);
        Assert.Equal(0, await db.AccountRoleAssignments.CountAsync());
        Assert.Equal(0, await db.OutboxMessages.CountAsync());
    }
}
