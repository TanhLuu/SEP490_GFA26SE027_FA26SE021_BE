using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.IAM.Infrastructure.Services;

/// <summary>Known local demo identity only. Never replaces operator bootstrap or relaxes password policy.</summary>
public sealed class DevelopmentSuperAdminSeeder(IHostEnvironment environment, IConfiguration configuration,
    IAMDbContext db, IAccountLifecycleStore accounts, IAuthorizationStore authorization,
    ISystemRoleAssignmentService assignments, TimeProvider clock)
{
    public const string Email = "tienanhhaha@gmail.com";
    public const string DisplayName = "BizConnect Development Super Admin";
    // Stable provenance markers in existing columns distinguish this flow from arbitrary email matches.
    public static readonly Guid AccountId = new("937e418b-8ec5-45c1-ae30-f7e6de49d3c1");
    private static readonly Guid SeedSourceId = new("c96abdb2-91a3-4f56-8ef9-f948b5dd2d6b");
    // NON-PRODUCTION data: generated and verified by AccountPasswordHasher, IdentityV3, 210000 iterations.
    // The sole nine-character exception is this initial seeded hash; no plaintext or policy override here.
    private const string InitialDevelopmentHash = "AQAAAAIAAzRQAAAAELGj36s4b7zM3n5CMToRxJKM6EpbdSHkdNfI7Hjho//z2jTmP3qNQezL64d0qOXGfA==";

    public async Task<bool> RunAsync(CancellationToken ct = default)
    {
        // Guard before resolving/using database state. Enabled alone cannot bypass the environment boundary.
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("DevelopmentSuperAdmin:Enabled"))
            return false;
        return await authorization.TransactionAsync(async cancel =>
        {
            var now = clock.GetUtcNow();
            var existing = await accounts.FindByEmailAsync(Email, cancel);
            if (existing is not null)
            {
                var role = await authorization.SystemRoleAsync("SUPER_ADMIN", cancel);
                var grant = role is null ? null : await authorization.DuplicateAsync(existing.AccountId, role.RoleId,
                    new Scope(ScopeType.PLATFORM, null), cancel);
                if (existing.AccountId != AccountId || existing.CreationSource != AccountCreationSource.BOOTSTRAP ||
                    existing.Status != AccountStatus.ACTIVE || existing.EmailVerifiedAt is null ||
                    role is null || role.Status != RoleStatus.ACTIVE || role.OwnerScopeType != OwnerScopeType.PLATFORM ||
                    role.OwnerScopeId is not null || grant is null || grant.GrantSourceType != RoleGrantSourceType.BOOTSTRAP ||
                    grant.GrantSourceId != SeedSourceId || grant.Status != RoleAssignmentStatus.ACTIVE ||
                    grant.RevokedAt is not null || grant.EffectiveFrom > now || grant.ExpiresAt is not null ||
                    await accounts.CredentialAsync(AccountId, cancel) is null ||
                    await accounts.SecurityAsync(AccountId, cancel) is null)
                    throw new InvalidOperationException("Shared Development SUPER_ADMIN conflicts with an existing or modified account. No account was adopted, promoted, repaired or password reset. Review the local database.");
                // Password/profile/MFA/session changes belong to their normal flows. Never restore seed values.
                return false;
            }
            if (await db.Accounts.AnyAsync(a => a.AccountId == AccountId, cancel))
                throw new InvalidOperationException("Shared Development SUPER_ADMIN provenance ID is already in use. Review the local database.");
            accounts.AddRegistration(new Account
            {
                AccountId = AccountId, Email = Email, DisplayName = DisplayName,
                Status = AccountStatus.ACTIVE, EmailVerifiedAt = now, CreationSource = AccountCreationSource.BOOTSTRAP,
                CreatedAt = now, UpdatedAt = now, StatusChangedAt = now
            }, new AccountSecurityState { AccountId = AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
                new PasswordCredential
                {
                    AccountId = AccountId, PasswordHash = InitialDevelopmentHash, Algorithm = "ASPNETCORE_IDENTITY_PBKDF2_V3",
                    PasswordChangedAt = now, CredentialVersion = 1, MustChangePassword = false
                });
            await authorization.FlushAsync(cancel);
            await assignments.GrantAsync(new(AccountId, "SUPER_ADMIN", ScopeType.PLATFORM, null,
                RoleGrantSourceType.BOOTSTRAP, SeedSourceId), cancel);
            return true;
        }, ct);
    }
}

// Registered after secure bootstrap. Testing hosts explicitly opt out, or opt in to Development for focused tests.
public sealed class DevelopmentSuperAdminStartup(IHostEnvironment environment, IConfiguration configuration,
    IServiceScopeFactory scopes, ILogger<DevelopmentSuperAdminStartup> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("DevelopmentSuperAdmin:Enabled")) return;
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IAuthorizationSeeder>().SeedAsync(ct);
        var created = await scope.ServiceProvider.GetRequiredService<DevelopmentSuperAdminSeeder>().RunAsync(ct);
        logger.LogInformation(created ? "Shared Development SUPER_ADMIN created for local demo only; mandatory MFA applies."
            : "Shared Development SUPER_ADMIN already exists; credentials and security state preserved.");
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
