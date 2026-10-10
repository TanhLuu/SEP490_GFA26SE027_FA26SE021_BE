using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Services;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;

[Trait("Category", "Persistence")]
public sealed class DevelopmentDataSeedTests
{
    private sealed class DatabaseScope : IAsyncDisposable
    {
        public PostgresFixture Fixture { get; } = new();
        public static async Task<DatabaseScope> CreateAsync()
        {
            var value = new DatabaseScope();
            await value.Fixture.InitializeAsync();
            return value;
        }
        public ValueTask DisposeAsync() => new(Fixture.DisposeAsync());
    }
    private sealed class SeedEnvironment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "DevelopmentDataSeedTests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
    private static async Task<int> Seed(AccountApiFactory api, string environment = "Development", bool enabled = true, IPasswordHasher? hasher = null)
    {
        using var scope = api.Services.CreateScope();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["DevelopmentSeed:Enabled"] = enabled.ToString() }).Build();
        var explicitArguments = hasher is null
            ? new object[] { new SeedEnvironment(environment), configuration }
            : new object[] { new SeedEnvironment(environment), configuration, hasher };
        return await ActivatorUtilities.CreateInstance<DevelopmentDataSeeder>(scope.ServiceProvider, explicitArguments).RunAsync();
    }

    [Fact]
    [Trait("Suite", "API")]
    public async Task Development_data_startup_creates_six_hash_only_accounts_and_enforces_login_status_and_no_authority()
    {
        await using var database = await DatabaseScope.CreateAsync();
        using var api = new AccountApiFactory(database.Fixture, authorizationSeed: true, developmentDataSeed: true);
        using var client = api.CreateClient();
        await using var db = database.Fixture.CreateContext();
        var expected = new[]
        {
            ("active1", AccountStatus.ACTIVE, true), ("active2", AccountStatus.ACTIVE, true),
            ("pending", AccountStatus.PENDING_VERIFICATION, false), ("locked", AccountStatus.SUSPENDED, true),
            ("suspended", AccountStatus.SUSPENDED, true), ("deactivated", AccountStatus.DEACTIVATED, true)
        };
        var accounts = await db.Accounts.OrderBy(a => a.AccountId).ToListAsync();
        Assert.Equal(6, accounts.Count);
        Assert.Equal(6, await db.AccountSecurityStates.CountAsync());
        Assert.Equal(6, await db.PasswordCredentials.CountAsync());
        for (var i = 0; i < expected.Length; i++)
        {
            var account = accounts[i];
            Assert.Equal(new Guid($"10000000-0000-0000-0000-{i + 1:000000000000}"), account.AccountId);
            Assert.Equal($"dev.{expected[i].Item1}@example.test", account.Email);
            Assert.Equal(expected[i].Item2, account.Status);
            Assert.Equal(expected[i].Item3, account.EmailVerifiedAt is not null);
            Assert.Equal(AccountCreationSource.BOOTSTRAP, account.CreationSource);
            var state = await db.AccountSecurityStates.SingleAsync(x => x.AccountId == account.AccountId);
            Assert.NotEqual(Guid.Empty, state.SecurityStamp);
            Assert.Null(state.LockedUntil); // Administrative suspension is independent of temporary failed-login lockout.
            Assert.Equal(0, state.FailedLoginCount);
            var credential = await db.PasswordCredentials.SingleAsync(x => x.AccountId == account.AccountId);
            Assert.True(credential.PasswordHash != "TestPass123!");
            Assert.Equal("ASPNETCORE_IDENTITY_PBKDF2_V3", credential.Algorithm);
            using var scope = api.Services.CreateScope();
            Assert.Equal(PasswordVerification.Success, scope.ServiceProvider.GetRequiredService<IPasswordHasher>().Verify(credential.PasswordHash, "TestPass123!"));
            Assert.Equal(1, credential.CredentialVersion);
            Assert.False(credential.MustChangePassword);
        }
        Assert.Equal(6, (await db.PasswordCredentials.Select(c => c.PasswordHash).ToListAsync()).Distinct().Count());
        Assert.Equal(3, await db.Roles.CountAsync(r => r.RoleType == RoleType.SYSTEM));
        Assert.Empty(await db.Roles.Where(r => r.RoleType == RoleType.CUSTOM).ToListAsync());
        Assert.Empty(await db.AccountRoleAssignments.ToListAsync());
        await AssertNoTransientArtifacts(db);

        using var login = await client.PostAsJsonAsync("/api/auth/login", new
        { email = "dev.active1@example.test", password = "TestPass123!", device = new { identifier = "seed-real-device" } });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var pair = (await login.Content.ReadFromJsonAsync<TokenPair>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/admin/accounts")).StatusCode);
        using var publicClient = api.CreateClient();
        using var secondLogin = await publicClient.PostAsJsonAsync("/api/auth/login", new { email = "dev.active2@example.test", password = "TestPass123!" });
        Assert.Equal(HttpStatusCode.OK, secondLogin.StatusCode);
        var second = (await secondLogin.Content.ReadFromJsonAsync<TokenPair>())!;
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/accounts/me/sessions/{second.SessionId}")).StatusCode);
        foreach (var (name, code) in new[]
        {
            ("pending", "EMAIL_VERIFICATION_REQUIRED"), ("locked", "ACCOUNT_SUSPENDED"),
            ("suspended", "ACCOUNT_SUSPENDED"), ("deactivated", "ACCOUNT_DEACTIVATED")
        })
        {
            using var denied = await publicClient.PostAsJsonAsync("/api/auth/login", new { email = $"dev.{name}@example.test", password = "TestPass123!" });
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            using var error = JsonDocument.Parse(await denied.Content.ReadAsStringAsync());
            Assert.Equal(code, error.RootElement.GetProperty("code").GetString());
        }
        using var wrong = await publicClient.PostAsJsonAsync("/api/auth/login", new { email = "dev.active1@example.test", password = "WrongPassword42!" });
        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.All(api.Logs.Entries, entry => Assert.DoesNotContain("TestPass123!", entry));
    }

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Development_data_seed_is_atomic_concurrent_restart_safe_environment_guarded_and_never_adopts_collisions()
    {
        await using var database = await DatabaseScope.CreateAsync();
        using var api = new AccountApiFactory(database.Fixture, developmentAdminSeed: true);
        using var client = api.CreateClient();
        await using var db = database.Fixture.CreateContext();
        var adminBefore = await AdminSnapshot(db);
        foreach (var name in new[] { "Production", "Staging", "Testing" }) Assert.Equal(0, await Seed(api, name));
        Assert.Equal(0, await Seed(api, enabled: false));
        Assert.Equal(1, await db.Accounts.CountAsync());
        var creations = await Task.WhenAll(Seed(api), Seed(api));
        Assert.Equal(new[] { 0, 6 }, creations.Order());
        Assert.Equal(7, await db.Accounts.CountAsync());
        Assert.Equal(1, await db.AccountRoleAssignments.CountAsync());
        Assert.True(adminBefore == await AdminSnapshot(db)); // Shared admin not touched by general seed.
        var id = new Guid("10000000-0000-0000-0000-000000000001");
        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = "dev.active1@example.test", password = "TestPass123!" });
        var pair = (await login.Content.ReadFromJsonAsync<TokenPair>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", pair.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.PatchAsJsonAsync("/api/accounts/me", new { displayName = "Preserve runtime profile", phone = "123" })).StatusCode);
        const string changed = "ChangedSeedPass42!";
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/accounts/me/change-password", new { currentPassword = "TestPass123!", newPassword = changed })).StatusCode);
        // Generate a real device, session, refresh token and optional MFA setup before restart.
        using var relogin = await client.PostAsJsonAsync("/api/auth/login", new { email = "dev.active1@example.test", password = changed, device = new { identifier = "seed-preserved-device" } });
        var current = (await relogin.Content.ReadFromJsonAsync<TokenPair>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", current.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/accounts/me/mfa/totp/setup", new { currentPassword = changed })).StatusCode);
        // Same account state mutation as admin workflow; seed must preserve it, not re-activate.
        await db.Accounts.Where(a => a.AccountId == id).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, AccountStatus.SUSPENDED));
        var before = await DatasetSnapshot(db);
        using (var restart = new AccountApiFactory(database.Fixture, developmentAdminSeed: true, developmentDataSeed: true))
        {
            using var restarted = restart.CreateClient();
            Assert.True(before == await DatasetSnapshot(db));
            using var scope = restart.Services.CreateScope();
            var credential = await db.PasswordCredentials.AsNoTracking().SingleAsync(c => c.AccountId == id);
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            Assert.Equal(PasswordVerification.Success, hasher.Verify(credential.PasswordHash, changed));
            Assert.Equal(PasswordVerification.Failed, hasher.Verify(credential.PasswordHash, "TestPass123!"));
        }
        // Verify a second ACTIVE account's default remains unchanged, and all changed state is no-op.
        Assert.Equal(0, await Seed(api));
        Assert.True(before == await DatasetSnapshot(db));
        await AssertCollisionsAndCredentialFailure();
    }

    private static async Task AssertNoTransientArtifacts(BizConnect.IAM.Infrastructure.Persistence.IAMDbContext db)
    {
        Assert.Equal(0, await db.Devices.CountAsync()); Assert.Equal(0, await db.Sessions.CountAsync());
        Assert.Equal(0, await db.RefreshTokens.CountAsync()); Assert.Equal(0, await db.MfaFactors.CountAsync());
        Assert.Equal(0, await db.MfaRecoveryCodes.CountAsync()); Assert.Equal(0, await db.AccountActionTokens.CountAsync());
        Assert.Equal(0, await db.AccessInvitations.CountAsync()); Assert.Equal(0, await db.InboxMessages.CountAsync());
        Assert.Equal(0, await db.OutboxMessages.CountAsync());
    }
    private static async Task<string> AdminSnapshot(BizConnect.IAM.Infrastructure.Persistence.IAMDbContext db) => JsonSerializer.Serialize(new
    {
        account = await db.Accounts.AsNoTracking().SingleAsync(a => a.AccountId == DevelopmentSuperAdminSeeder.AccountId),
        state = await db.AccountSecurityStates.AsNoTracking().SingleAsync(a => a.AccountId == DevelopmentSuperAdminSeeder.AccountId),
        credential = await db.PasswordCredentials.AsNoTracking().SingleAsync(a => a.AccountId == DevelopmentSuperAdminSeeder.AccountId),
        assignments = await db.AccountRoleAssignments.AsNoTracking().OrderBy(a => a.AssignmentId).ToListAsync()
    });
    private static async Task<string> DatasetSnapshot(BizConnect.IAM.Infrastructure.Persistence.IAMDbContext db) => JsonSerializer.Serialize(new
    {
        accounts = await db.Accounts.AsNoTracking().OrderBy(a => a.AccountId).ToListAsync(),
        states = await db.AccountSecurityStates.AsNoTracking().OrderBy(a => a.AccountId).ToListAsync(),
        credentials = await db.PasswordCredentials.AsNoTracking().OrderBy(a => a.AccountId).ToListAsync(),
        sessions = await db.Sessions.AsNoTracking().OrderBy(a => a.SessionId).Select(a => new
        {
            a.SessionId, a.AccountId, a.DeviceId, a.CreatedAt, a.LastSeenAt, a.IdleExpiresAt,
            a.AbsoluteExpiresAt, a.MfaVerifiedAt, a.RevokedAt, a.RevokedByAccountId, a.RevokeReason
        }).ToListAsync(),
        devices = await db.Devices.AsNoTracking().OrderBy(a => a.DeviceId).ToListAsync(),
        refresh = await db.RefreshTokens.AsNoTracking().OrderBy(a => a.RefreshTokenId).ToListAsync(),
        factors = await db.MfaFactors.AsNoTracking().OrderBy(a => a.FactorId).ToListAsync(),
        events = await db.OutboxMessages.AsNoTracking().OrderBy(a => a.EventId).ToListAsync()
    });
    private sealed class FailingHasher(IPasswordHasher inner) : IPasswordHasher
    {
        private int calls;
        public string Algorithm => inner.Algorithm;
        public string HashPassword(string password) => ++calls == 3 ? throw new InvalidOperationException("Injected credential creation failure") : inner.HashPassword(password);
        public PasswordVerification Verify(string hash, string password) => inner.Verify(hash, password);
    }
    private static async Task AssertCollisionsAndCredentialFailure()
    {
        await using var database = await DatabaseScope.CreateAsync();
        using var api = new AccountApiFactory(database.Fixture);
        using var client = api.CreateClient();
        await using var db = database.Fixture.CreateContext();
        using (var scope = api.Services.CreateScope())
            await Assert.ThrowsAsync<InvalidOperationException>(() => Seed(api, hasher: new FailingHasher(scope.ServiceProvider.GetRequiredService<IPasswordHasher>())));
        Assert.Equal(0, await db.Accounts.CountAsync()); Assert.Equal(0, await db.AccountSecurityStates.CountAsync());
        Assert.Equal(0, await db.PasswordCredentials.CountAsync());
        using var registered = await client.PostAsJsonAsync("/api/auth/register", new { email = "DEV.DEACTIVATED@EXAMPLE.TEST", password = "CollisionExample42!", displayName = "Unrelated user" });
        Assert.Equal(HttpStatusCode.Created, registered.StatusCode);
        var before = await DatasetSnapshot(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Seed(api));
        Assert.True(before == await DatasetSnapshot(db));
        var ordinary = await db.Accounts.SingleAsync();
        ordinary.CreationSource = AccountCreationSource.BOOTSTRAP; await db.SaveChangesAsync();
        before = await DatasetSnapshot(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Seed(api));
        Assert.True(before == await DatasetSnapshot(db));
        Assert.Equal(1, await db.Accounts.CountAsync()); // The five earlier staged seed graphs all rolled back.
        Assert.Equal(0, await db.AccountRoleAssignments.CountAsync());
    }
}
