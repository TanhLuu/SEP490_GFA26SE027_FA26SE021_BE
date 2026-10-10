using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace BizConnect.IAM.Infrastructure.Services;

/// <summary>Creates missing local demo accounts only. DEVELOPMENT ONLY — NEVER PRODUCTION.</summary>
public sealed class DevelopmentDataSeeder(IHostEnvironment environment, IConfiguration configuration,
    IAccountLifecycleStore accounts, IAuthorizationStore transactions,
    IPasswordHasher passwords, PasswordPolicy policy, TimeProvider clock)
{
    // Intentional public Development data. Always hash with the real configured adaptive hasher.
    public const string InitialPassword = "TestPass123!";
    public sealed record Definition(Guid AccountId, string Email, string DisplayName, AccountStatus Status, bool Verified);
    public static IReadOnlyList<Definition> Accounts { get; } = Array.AsReadOnly(new[]
    {
        new Definition(new("10000000-0000-0000-0000-000000000001"), "dev.active1@example.test", "Dev Active User 1", AccountStatus.ACTIVE, true),
        new Definition(new("10000000-0000-0000-0000-000000000002"), "dev.active2@example.test", "Dev Active User 2", AccountStatus.ACTIVE, true),
        new Definition(new("10000000-0000-0000-0000-000000000003"), "dev.pending@example.test", "Dev Pending User", AccountStatus.PENDING_VERIFICATION, false),
        new Definition(new("10000000-0000-0000-0000-000000000004"), "dev.locked@example.test", "Dev Suspended User (legacy fixture)", AccountStatus.SUSPENDED, true),
        new Definition(new("10000000-0000-0000-0000-000000000005"), "dev.suspended@example.test", "Dev Suspended User", AccountStatus.SUSPENDED, true),
        new Definition(new("10000000-0000-0000-0000-000000000006"), "dev.deactivated@example.test", "Dev Deactivated User", AccountStatus.DEACTIVATED, true)
    });

    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        // Check before database work. A flag alone cannot enable seed in another environment.
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("DevelopmentSeed:Enabled")) return 0;
        policy.Validate(InitialPassword);
        // Reuse the bootstrap transaction/advisory lock to serialize concurrent startup processes.
        // All six required graphs commit together; collisions/failures leave no partial dataset.
        return await transactions.TransactionAsync(async cancel =>
        {
            var created = 0;
            var now = clock.GetUtcNow();
            foreach (var seed in Accounts)
            {
                var email = AccountValidation.Email(seed.Email);
                var byEmail = await accounts.FindByEmailAsync(email, cancel);
                var byId = await accounts.FindAccountAsync(seed.AccountId, cancel);
                if (byEmail is not null && byEmail.AccountId != seed.AccountId ||
                    byId is not null && (byId.CreationSource != AccountCreationSource.BOOTSTRAP ||
                        !string.Equals(byId.Email, email, StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Development seed identity/email conflicts with an existing account. No account was adopted or overwritten; review the local database.");
                if (byId is not null)
                {
                    if (await accounts.SecurityAsync(seed.AccountId, cancel) is null ||
                        await accounts.CredentialAsync(seed.AccountId, cancel) is null)
                        throw new InvalidOperationException("Development seed account graph is incomplete. No credential or security state was repaired; review the local database.");
                    // Existing status/profile/password/stamp/MFA/sessions are runtime-owned, never reconciled.
                    continue;
                }
                var profile = AccountValidation.Profile(seed.DisplayName, null);
                accounts.AddRegistration(new Account
                {
                    AccountId = seed.AccountId, Email = email, DisplayName = profile.DisplayName,
                    Status = seed.Status, EmailVerifiedAt = seed.Verified ? now : null,
                    CreationSource = AccountCreationSource.BOOTSTRAP,
                    CreatedAt = now, UpdatedAt = now, StatusChangedAt = now
                }, new AccountSecurityState
                {
                    AccountId = seed.AccountId,
                    // A security stamp is a fresh invalidation nonce, not a seed entity identity.
                    SecurityStamp = Guid.NewGuid(), UpdatedAt = now
                }, new PasswordCredential
                {
                    AccountId = seed.AccountId, PasswordHash = passwords.HashPassword(InitialPassword),
                    Algorithm = passwords.Algorithm, PasswordChangedAt = now,
                    CredentialVersion = 1, MustChangePassword = false
                });
                created++;
            }
            return created;
        }, ct);
    }
}

// Uses the existing sequential hosted startup pipeline after DevelopmentSuperAdminStartup.
public sealed class DevelopmentDataStartup(IHostEnvironment environment, IConfiguration configuration,
    IServiceScopeFactory scopes, ILogger<DevelopmentDataStartup> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        if (!environment.IsDevelopment() || !configuration.GetValue<bool>("DevelopmentSeed:Enabled")) return;
        using var scope = scopes.CreateScope();
        var created = await scope.ServiceProvider.GetRequiredService<DevelopmentDataSeeder>().RunAsync(ct);
        logger.LogInformation("Development demo accounts: {CreatedCount} created; existing account state preserved. Never use this dataset in production.", created);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
