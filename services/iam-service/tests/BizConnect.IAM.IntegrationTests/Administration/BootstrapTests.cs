using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Administration;

public sealed partial class AdministrationWorkflowTests
{
    private static BootstrapSuperAdminOptions BootstrapInputs() => new()
    {
        Enabled = true, Email = $"operator-{Guid.NewGuid():N}@example.test", DisplayName = "Operator",
        // Generated at runtime, including surrounding spaces to verify password preservation.
        InitialPassword = " Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)) + " "
    };
    private Task<BootstrapSuperAdminResult> Bootstrap(BootstrapSuperAdminOptions options) => Service(sp =>
        new SuperAdminBootstrapService(options, sp.GetRequiredService<IAccountLifecycleStore>(),
            sp.GetRequiredService<ISystemRoleAssignmentService>(), sp.GetRequiredService<IAuthorizationStore>(),
            sp.GetRequiredService<ILastSuperAdminGuard>(), sp.GetRequiredService<IPasswordHasher>(),
            sp.GetRequiredService<PasswordPolicy>(), sp.GetRequiredService<TimeProvider>()).RunAsync());

    [Fact]
    [Trait("Suite", "API")]
    public async Task First_run_bootstrap_is_hash_only_restart_safe_and_requires_mfa_over_http()
    {
        var inputs = BootstrapInputs();
        var normalized = inputs.Email;
        inputs.Email = " " + inputs.Email.ToUpperInvariant() + " ";
        // A normal API host never provisions an operator account, even when old startup flags exist.
        using var client = api.CreateClient();
        Assert.Equal(BootstrapSuperAdminResult.Created, await Bootstrap(inputs));
        await using var db = fixture.CreateContext();
        var account = await db.Accounts.AsNoTracking().SingleAsync();
        var state = await db.AccountSecurityStates.AsNoTracking().SingleAsync();
        var credential = await db.PasswordCredentials.AsNoTracking().SingleAsync();
        var assignment = await db.AccountRoleAssignments.AsNoTracking().SingleAsync();
        var role = await db.Roles.AsNoTracking().SingleAsync(r => r.RoleId == assignment.RoleId);
        Assert.Equal(normalized, account.Email);
        Assert.Equal(AccountStatus.ACTIVE, account.Status);
        Assert.Equal(AccountCreationSource.BOOTSTRAP, account.CreationSource);
        Assert.NotNull(account.EmailVerifiedAt);
        Assert.Equal(account.AccountId, state.AccountId);
        Assert.NotEqual(Guid.Empty, state.SecurityStamp);
        Assert.Equal("ASPNETCORE_IDENTITY_PBKDF2_V3", credential.Algorithm);
        Assert.Equal(PasswordVerification.Success, await Service(sp => Task.FromResult(sp.GetRequiredService<IPasswordHasher>().Verify(credential.PasswordHash, inputs.InitialPassword))));
        Assert.Equal(PasswordVerification.Failed, await Service(sp => Task.FromResult(sp.GetRequiredService<IPasswordHasher>().Verify(credential.PasswordHash, inputs.InitialPassword.Trim()))));
        Assert.True(credential.MustChangePassword);
        Assert.Equal("SUPER_ADMIN", role.Code);
        Assert.Equal(RoleType.SYSTEM, role.RoleType);
        Assert.Equal(OwnerScopeType.PLATFORM, role.OwnerScopeType);
        Assert.Null(role.OwnerScopeId);
        Assert.Equal(ScopeType.PLATFORM, assignment.TargetScopeType);
        Assert.Null(assignment.TargetScopeId);
        Assert.Equal(RoleGrantSourceType.BOOTSTRAP, assignment.GrantSourceType);
        Assert.Equal(RoleAssignmentStatus.ACTIVE, assignment.Status);
        Assert.Equal(3, await db.Roles.CountAsync(r => r.RoleType == RoleType.SYSTEM));
        Assert.Empty(await db.AccountActionTokens.ToListAsync());
        Assert.Empty(await db.MfaFactors.ToListAsync());
        var eventCount = await db.OutboxMessages.CountAsync();
        var changedInputs = BootstrapInputs();
        changedInputs.InitialPassword = ""; changedInputs.DisplayName = "";
        Assert.Equal(BootstrapSuperAdminResult.ExistingAdmin, await Bootstrap(changedInputs));
        Assert.Equal(BootstrapSuperAdminResult.ExistingAdmin, await Bootstrap(new()));
        Assert.Equal(credential.PasswordHash, (await db.PasswordCredentials.AsNoTracking().SingleAsync()).PasswordHash);
        Assert.Equal(state.SecurityStamp, (await db.AccountSecurityStates.AsNoTracking().SingleAsync()).SecurityStamp);
        Assert.Equal(assignment.AssignmentId, (await db.AccountRoleAssignments.AsNoTracking().SingleAsync()).AssignmentId);
        Assert.Equal(eventCount, await db.OutboxMessages.CountAsync());

        using var login = await client.PostAsJsonAsync("/api/auth/login", new { email = normalized, password = inputs.InitialPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var challenge = (await login.Content.ReadFromJsonAsync<MfaChallengeResult>())!;
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", challenge.AuthenticationStatus);
        client.DefaultRequestHeaders.Authorization = new("Bearer", challenge.MfaChallengeToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/accounts")).StatusCode);
        client.DefaultRequestHeaders.Authorization = null;
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/setup", new { challengeToken = challenge.MfaChallengeToken })).StatusCode);
        var newPassword = "New-Aa1!" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/auth/initial-password", new { challengeToken = challenge.MfaChallengeToken, newPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/initial-password", new { challengeToken = challenge.MfaChallengeToken, newPassword })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/auth/login", new { email = normalized, password = inputs.InitialPassword })).StatusCode);
        using var relogin = await client.PostAsJsonAsync("/api/auth/login", new { email = normalized, password = newPassword });
        challenge = (await relogin.Content.ReadFromJsonAsync<MfaChallengeResult>())!;
        Assert.Equal("MFA_ENROLLMENT_REQUIRED", challenge.AuthenticationStatus);
        using var setupResponse = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/setup", new { challengeToken = challenge.MfaChallengeToken });
        Assert.Equal(HttpStatusCode.OK, setupResponse.StatusCode);
        var setup = (await setupResponse.Content.ReadFromJsonAsync<MfaSetupResult>())!;
        var code = new Totp(Base32Encoding.ToBytes(setup.ManualKey)).ComputeTotp(api.Clock.GetUtcNow().UtcDateTime);
        using var complete = await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm", new { challengeToken = challenge.MfaChallengeToken, setup.FactorId, code });
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        var enrollment = (await complete.Content.ReadFromJsonAsync<MfaEnrollmentResult>())!;
        client.DefaultRequestHeaders.Authorization = new("Bearer", enrollment.Tokens.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/accounts")).StatusCode);
        var persistedFactor = await db.MfaFactors.AsNoTracking().SingleAsync();
        var persistedSession = await db.Sessions.AsNoTracking().SingleAsync(x => x.RevokedAt == null);
        Assert.Equal(BootstrapSuperAdminResult.ExistingAdmin, await Bootstrap(changedInputs));
        Assert.Equal(persistedFactor.SecretCiphertext, (await db.MfaFactors.AsNoTracking().SingleAsync()).SecretCiphertext);
        Assert.Equal(persistedSession.RevokedAt, (await db.Sessions.AsNoTracking().SingleAsync(x => x.SessionId == persistedSession.SessionId)).RevokedAt);
        var serialized = JsonSerializer.Serialize(new { account, state, credential, assignment, events = await db.OutboxMessages.AsNoTracking().ToListAsync() });
        Assert.DoesNotContain(inputs.InitialPassword, serialized);
        Assert.All(api.Logs.Entries, entry => Assert.DoesNotContain(inputs.InitialPassword, entry));
    }

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Bootstrap_disabled_invalid_collision_and_failed_grant_leave_no_privilege_or_partial_account()
    {
        Assert.Equal(BootstrapSuperAdminResult.Disabled, await Bootstrap(new()));
        var inputs = BootstrapInputs();
        foreach (var field in new[] { "email", "password", "name" })
        {
            var invalid = BootstrapInputs();
            if (field == "email") invalid.Email = "invalid";
            if (field == "password") invalid.InitialPassword = "weak";
            if (field == "name") invalid.DisplayName = "";
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Bootstrap(invalid));
            Assert.DoesNotContain(invalid.InitialPassword, error.ToString());
        }
        await using var db = fixture.CreateContext();
        Assert.Equal(0, await db.Accounts.CountAsync());
        // Force a grant failure after the account flush: the outer transaction must roll it all back.
        var role = await db.Roles.SingleAsync(r => r.Code == "SUPER_ADMIN");
        role.Status = RoleStatus.INACTIVE; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<IamException>(() => Bootstrap(inputs));
        Assert.Equal(0, await db.Accounts.CountAsync());
        Assert.Equal(0, await db.PasswordCredentials.CountAsync());
        Assert.Equal(0, await db.AccountSecurityStates.CountAsync());
        Assert.Equal(0, await db.AccountRoleAssignments.CountAsync());
        Assert.Equal(0, await db.OutboxMessages.CountAsync());
        role.Status = RoleStatus.ACTIVE; await db.SaveChangesAsync();
        var ordinary = await Account(inputs.Email);
        var before = await db.PasswordCredentials.AsNoTracking().SingleAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Bootstrap(inputs));
        Assert.Equal(1, await db.Accounts.CountAsync());
        Assert.Equal(0, await db.AccountRoleAssignments.CountAsync());
        Assert.Equal(before.PasswordHash, (await db.PasswordCredentials.AsNoTracking().SingleAsync()).PasswordHash);
        Assert.Equal(AccountCreationSource.SELF_REGISTRATION, (await db.Accounts.AsNoTracking().SingleAsync()).CreationSource);
        Assert.Equal(ordinary.DisplayName, (await db.Accounts.AsNoTracking().SingleAsync()).DisplayName);
    }

    [Fact]
    [Trait("Suite", "Infrastructure")]
    public async Task Concurrent_bootstrap_instances_with_different_emails_create_one_admin_without_mfa_dependency()
    {
        var first = BootstrapInputs(); var second = BootstrapInputs();
        var results = await Task.WhenAll(Bootstrap(first), Bootstrap(second));
        Assert.Single(results, x => x == BootstrapSuperAdminResult.Created);
        Assert.Single(results, x => x == BootstrapSuperAdminResult.ExistingAdmin);
        await using var db = fixture.CreateContext();
        Assert.Equal(1, await db.Accounts.CountAsync());
        Assert.Equal(1, await db.PasswordCredentials.CountAsync());
        Assert.Equal(1, await db.AccountSecurityStates.CountAsync());
        Assert.Equal(1, await db.AccountRoleAssignments.CountAsync());
        Assert.Empty(await db.MfaFactors.ToListAsync());
        var assignment = await db.AccountRoleAssignments.SingleAsync();
        // Expired or revoked grants do not satisfy the shared usable-admin query.
        using var scope = api.Services.CreateScope();
        var guard = scope.ServiceProvider.GetRequiredService<ILastSuperAdminGuard>();
        Assert.True(await guard.HasUsableSuperAdminAsync(api.Clock.GetUtcNow(), default));
        assignment.ExpiresAt = api.Clock.GetUtcNow(); await db.SaveChangesAsync();
        Assert.False(await guard.HasUsableSuperAdminAsync(api.Clock.GetUtcNow(), default));
        assignment.ExpiresAt = null; assignment.RevokedAt = api.Clock.GetUtcNow(); await db.SaveChangesAsync();
        Assert.False(await guard.HasUsableSuperAdminAsync(api.Clock.GetUtcNow(), default));
    }
}
