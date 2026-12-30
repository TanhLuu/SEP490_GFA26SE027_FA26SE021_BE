using BizConnect.IAM.Infrastructure.Persistence.Seeding;
using BizConnect.Persistence;
﻿using BizConnect.Tenancy;
using BizConnect.Caching;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Infrastructure.External;
using Microsoft.Extensions.Hosting;

namespace BizConnect.IAM.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOwnedDatabase<IAMDbContext>(options => new IAMDbContext(options));
        services.AddHostedService<AuthorizationSeedStartup>();
        // These commands are the record of who administers an association or owns a company (IProvisioningLedger).
        services.AddIntegrationRetention<IAMDbContext>(configuration, keepTypes:
            [BizConnect.IAM.Application.Features.Administration.Commands.ProvisionAdministrator.ProvisionAdministratorCommandHandler.EventType,
             BizConnect.IAM.Application.Features.Authorization.Commands.PlatformTenantAccess.PlatformTenantAccessCommandHandler.EventType,
             BizConnect.IAM.Application.Features.Authorization.Commands.CompanyOwnerAccess.CompanyOwnerAccessCommandHandler.EventType]);
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
        // Encryption keys of personal data (phone, contact e-mail); Production refuses to start without them.
        services.AddSingleton(BizConnect.Protection.PersonalData.Configure(configuration));
        services.AddTenantSession();
        // Session validation state in Redis (Redis:Sessions:Enabled); every security-relevant write invalidates it.
        services.AddSingleton<Security.SessionStateCache>();
        services.AddSingleton<Security.SessionStateInvalidation>();
        services.AddDbContext<IAMDbContext>((sp, options) => options.UseNpgsql(connectionString).WithRedisInvalidation(sp).UseTenantSession(sp)
            .AddInterceptors(sp.GetRequiredService<Security.SessionStateInvalidation>()));
        services.TryAddSingleton(TimeProvider.System);
        services.AddOptions<PasswordPolicyOptions>().Bind(configuration.GetSection("PasswordPolicy"))
            .Validate(x => x.MinimumLength >= 8 && x.MaximumLength >= x.MinimumLength && x.MaximumLength <= 128
                && x.RequireUppercase && x.RequireLowercase && x.RequireDigit && x.RequireNonAlphanumeric,
                "Password length configuration is invalid.").ValidateOnStart();
        services.AddOptions<AccountActionTokenOptions>().Bind(configuration.GetSection("AccountActionTokens"))
            .Validate(x => x.EmailVerificationLifetime > TimeSpan.Zero && x.EmailVerificationLifetime <= TimeSpan.FromDays(30)
                && x.PasswordResetLifetime > TimeSpan.Zero && x.PasswordResetLifetime <= TimeSpan.FromDays(1)
                && x.RequestCooldown >= TimeSpan.Zero && x.RequestCooldown <= TimeSpan.FromDays(1),
                "Action token duration configuration is invalid.").ValidateOnStart();
        services.AddOptions<PasswordHasherOptions>()
            .Configure(x => x.IterationCount = 210_000)
            .Bind(configuration.GetSection("PasswordHashing"))
            .Validate(x => x.IterationCount >= 100_000 && x.IterationCount <= 2_000_000
                && x.CompatibilityMode == PasswordHasherCompatibilityMode.IdentityV3,
                "Password hashing must use IdentityV3 and an appropriate work factor.").ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<PasswordPolicyOptions>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<AccountActionTokenOptions>>().Value);
        services.AddSingleton<IPasswordHasher, AccountPasswordHasher>();
        services.AddSingleton<ISecureTokenService, SecureTokenService>();
        services.AddScoped<IAccountLifecycleStore, AccountLifecycleStore>();
        services.AddOptions<NotificationEmailOptions>().Bind(configuration.GetSection("NotificationEmail"))
            .Validate<IHostEnvironment>((x, env) => x.IsValid(env.IsDevelopment()), "IAM Notification email configuration is invalid.").ValidateOnStart();
        services.AddHttpClient<NotificationEmailSender>(client =>
        {
            // Notification allows 30s for SMTP, 2s for disconnect and 5s to finalize its durable attempt.
            client.Timeout = TimeSpan.FromSeconds(45);
            client.MaxResponseContentBufferSize = 32768;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(3)
        }).RemoveAllLoggers();
        services.AddTransient<IAccountActionMessageSender>(sp => sp.GetRequiredService<NotificationEmailSender>());
        services.AddHttpClient<PushSignInReporter>(client =>
        {
            // Notification may first wait for a push being sent to the same phone (15s at most).
            client.Timeout = TimeSpan.FromSeconds(20);
            client.MaxResponseContentBufferSize = 32768;
        }).ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
        {
            AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(3)
        }).RemoveAllLoggers();
        services.AddScoped<PushSignInReader>();
        services.AddHostedService<PushSignInSyncWorker>();
        services.AddOptions<LoginSecurityOptions>().Bind(configuration.GetSection("LoginSecurity"))
            .Validate(x => x.MaxFailedAttempts > 0 && x.MaxFailedAttempts <= 100 && x.LockoutDuration > TimeSpan.Zero
                && x.LockoutDuration <= TimeSpan.FromDays(1), "Login security configuration is invalid.").ValidateOnStart();
        services.AddOptions<SessionOptions>().Bind(configuration.GetSection("Session"))
            .Validate(x => x.IdleTimeout > TimeSpan.Zero && x.AbsoluteLifetime >= x.IdleTimeout && x.AbsoluteLifetime <= TimeSpan.FromDays(90)
                && x.ActivityUpdateInterval > TimeSpan.Zero && x.ActivityUpdateInterval < x.IdleTimeout,
                "Session configuration is invalid.").ValidateOnStart();
        services.AddOptions<RefreshTokenOptions>().Bind(configuration.GetSection("RefreshToken"))
            .Validate(x => x.Lifetime > TimeSpan.Zero && x.Lifetime <= TimeSpan.FromDays(90), "Refresh configuration is invalid.").ValidateOnStart();
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection("Jwt"))
            .Validate(x => !string.IsNullOrWhiteSpace(x.Issuer) && !string.IsNullOrWhiteSpace(x.Audience)
                && !string.IsNullOrWhiteSpace(x.KeyId) && x.AccessTokenLifetime > TimeSpan.Zero && x.AccessTokenLifetime <= TimeSpan.FromHours(1)
                && x.ClockSkew >= TimeSpan.Zero && x.ClockSkew <= TimeSpan.FromMinutes(1), "JWT configuration is invalid.").ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<LoginSecurityOptions>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<SessionOptions>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<RefreshTokenOptions>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<JwtOptions>>().Value);
        services.AddSingleton<IRsaSigningKeys>(sp => new FileRsaSigningKeys(
            DevelopmentRsaKeys.Resolve(sp.GetRequiredService<JwtOptions>(), sp.GetRequiredService<IHostEnvironment>())));
        services.AddSingleton<IAccessTokenService, JwtAccessTokenService>();
        services.AddSingleton<IStepUpTokenService, JwtStepUpTokenService>();
        services.AddSingleton<IDummyPasswordVerifier, DummyPasswordVerifier>();
        services.AddHostedService<AuthenticationStartup>();
        services.AddScoped<IAuthenticationStore, AuthenticationStore>();
        services.AddScoped<ISessionAccessValidator, SessionAccessValidator>();
        services.AddOptions<TotpOptions>().Bind(configuration.GetSection("Totp"))
            .Validate(x => !string.IsNullOrWhiteSpace(x.Issuer) && x.Issuer.Length <= 100 && x.Digits == 6 && x.PeriodSeconds == 30
                && x.AllowedPastWindows is >= 0 and <= 1 && x.AllowedFutureWindows is >= 0 and <= 1
                && x.MfaChallengeLifetime > TimeSpan.Zero && x.MfaChallengeLifetime <= TimeSpan.FromMinutes(10)
                && x.RecentMfaLifetime > TimeSpan.Zero && x.RecentMfaLifetime <= TimeSpan.FromMinutes(30)
                && x.SetupLifetime > TimeSpan.Zero && x.SetupLifetime <= TimeSpan.FromHours(1)
                && x.RecoveryCodeCount is >= 1 and <= 20, "TOTP configuration is invalid.").ValidateOnStart();
        services.AddOptions<MfaEncryptionOptions>().Bind(configuration.GetSection("MfaEncryption"))
            .Validate(x => x.IsValid(), "MFA encryption configuration is invalid.").ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<TotpOptions>>().Value);
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<MfaEncryptionOptions>>().Value);
        services.AddSingleton<IMfaSecretProtector, AesMfaSecretProtector>();
        services.AddSingleton<ITotpService, TotpService>();
        services.AddSingleton<IRecoveryCodeService, RecoveryCodeService>();
        services.AddSingleton<IMfaChallengeTokens, MfaChallengeTokens>();
        services.AddScoped<IMfaStore, MfaStore>();
        services.AddScoped<IMfaRequirementEvaluator, MfaStore>();
        services.AddScoped<IAdministrationRoleReader, MfaStore>();
        services.AddScoped<IAuthorizationStore, AuthorizationStore>();
        services.AddScoped<IRoleHolderReader, RoleHolderReader>();
        services.AddScoped<IAuthorizationSeeder, AuthorizationSeeder>();
        services.AddScoped<IAccountAdministrationStore, AccountAdministrationStore>();
        services.AddScoped<ILastSuperAdminGuard, AccountAdministrationStore>();
        services.AddTransient<IStaffWelcomeMessageSender>(sp => sp.GetRequiredService<NotificationEmailSender>());
        services.AddTransient<IAdministratorWelcomeSender>(sp => sp.GetRequiredService<NotificationEmailSender>());
        services.AddScoped<ProvisioningStore>();
        services.AddScoped<IProvisioningLedger>(sp => sp.GetRequiredService<ProvisioningStore>());
        services.AddScoped<IProvisioningLookups>(sp => sp.GetRequiredService<ProvisioningStore>());
        services.AddScoped<BizConnect.IAM.Application.Features.CompanyOwners.ICompanyOwnerLookup, CompanyOwnerLookup>();
        services.AddScoped<BizConnect.IAM.Application.Features.CompanyOwners.ICompanyApplicantLookup, CompanyOwnerLookup>();
        // Creation inputs are validated under the RBAC lock only when provisioning is needed.
        // A usable administrator makes bootstrap a no-op even after inputs change or are removed.
        services.AddOptions<Application.Features.Administration.BootstrapSuperAdminOptions>().Bind(configuration.GetSection("BootstrapSuperAdmin"));
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<Application.Features.Administration.BootstrapSuperAdminOptions>>().Value);
        // Account creation is operator-only via --bootstrap-super-admin, never API startup.
        services.AddScoped<IntegrationContext>();
        services.AddOptions<TokenRetentionOptions>().Bind(configuration.GetSection("TokenRetention"))
            .Validate(x => x.IsValid(), "Token retention settings are invalid.").ValidateOnStart();
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<TokenRetentionOptions>>().Value);
        services.AddScoped<TokenRetentionService>();
        services.AddHostedService<TokenRetentionWorker>();
        services.AddScoped<BizConnect.IAM.Application.Features.B2B.ICompanyRepresentationReader, BizConnect.IAM.Infrastructure.Persistence.Stores.CompanyRepresentationReader>();
        services.AddScoped<BizConnect.IAM.Application.Features.Insights.IInsightsReader, InsightsReader>();
        services.AddScoped<EngagementSignalReader>();
        services.AddScoped<BizConnect.IAM.Application.Features.Insights.IEngagementSignalReader>(sp=>sp.GetRequiredService<EngagementSignalReader>());
        services.AddScoped<BizConnect.IAM.Application.Features.Insights.ITenantAdministratorReader>(sp=>sp.GetRequiredService<EngagementSignalReader>());
        services.AddScoped<BizConnect.IAM.Application.Features.Insights.IAuditActorNameReader>(sp=>sp.GetRequiredService<EngagementSignalReader>());
        services.AddHttpClient<BizConnect.IAM.Application.Abstractions.ITenantMutationGate, BizConnect.IAM.Infrastructure.External.PlatformTenantMutationGate>(client =>
        { client.Timeout = TimeSpan.FromSeconds(5); client.MaxResponseContentBufferSize = 16384; })
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }).RemoveAllLoggers();
        return services;
    }
}
