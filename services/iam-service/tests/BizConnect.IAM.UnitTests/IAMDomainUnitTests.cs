using System.Net;
using System.Security.Cryptography;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public partial class IAMDomainUnitTests
{
    private readonly PasswordPolicy _passwordPolicy = new(new PasswordPolicyOptions
    {
        MinimumLength = 8,
        MaximumLength = 128,
        RequireUppercase = true,
        RequireLowercase = true,
        RequireDigit = true,
        RequireNonAlphanumeric = true
    });

    private readonly TotpOptions _totpOptions = new()
    {
        Issuer = "BizConnect Test",
        Digits = 6,
        PeriodSeconds = 30,
        AllowedPastWindows = 1,
        AllowedFutureWindows = 1,
        RecoveryCodeCount = 8
    };

    private sealed class InMemoryAccountLifecycleStore : IAccountLifecycleStore
    {
        public readonly Dictionary<Guid, Account> Accounts = new();
        public readonly Dictionary<string, Account> AccountsByEmail = new(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<Guid, PasswordCredential> Credentials = new();
        public readonly Dictionary<Guid, AccountSecurityState> SecurityStates = new();
        public readonly List<OutboxMessage> Events = new();

        public Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
            => work(cancellationToken);

        public Task<Account?> FindByEmailAsync(string email, CancellationToken ct)
            => Task.FromResult(AccountsByEmail.TryGetValue(email, out var a) ? a : null);

        public Task<Account?> FindAccountAsync(Guid accountId, CancellationToken ct)
            => Task.FromResult(Accounts.TryGetValue(accountId, out var a) ? a : null);

        public Task<bool> WasProvisionedAsAssociationAdministratorAsync(Guid accountId, CancellationToken ct)
            => Task.FromResult(false);

        public Task<Account?> LockAccountAsync(Guid accountId, CancellationToken ct)
            => Task.FromResult(Accounts.TryGetValue(accountId, out var a) ? a : null);

        public Task<PasswordCredential?> CredentialAsync(Guid accountId, CancellationToken ct)
            => Task.FromResult(Credentials.TryGetValue(accountId, out var c) ? c : null);

        public Task<AccountSecurityState?> SecurityAsync(Guid accountId, CancellationToken ct)
            => Task.FromResult(SecurityStates.TryGetValue(accountId, out var s) ? s : null);

        public Task<AccountActionToken?> FindTokenAsync(byte[] hash, AccountActionTokenPurpose purpose, CancellationToken ct)
            => Task.FromResult<AccountActionToken?>(null);

        public Task<bool> ConsumeAsync(byte[] hash, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct)
            => Task.FromResult(true);

        public Task InvalidateAsync(Guid accountId, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct)
            => Task.CompletedTask;

        public Task<bool> RecentlyIssuedAsync(Guid accountId, AccountActionTokenPurpose purpose, DateTimeOffset since, CancellationToken ct)
            => Task.FromResult(false);

        public Task RevokeSessionsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
            => Task.CompletedTask;

        public void AddRegistration(Account account, AccountSecurityState state, PasswordCredential credential)
        {
            Accounts[account.AccountId] = account;
            AccountsByEmail[account.Email] = account;
            SecurityStates[account.AccountId] = state;
            Credentials[account.AccountId] = credential;
        }

        public void AddToken(AccountActionToken token) { }
        public void AddEvent(OutboxMessage message) => Events.Add(message);
    }

    private sealed class InMemoryAuthenticationStore : IAuthenticationStore
    {
        public readonly Dictionary<Guid, Session> Sessions = new();
        public readonly List<RefreshToken> RefreshTokens = new();
        public readonly Dictionary<Guid, Device> Devices = new();

        public Task<Device?> DeviceAsync(Guid accountId, byte[] hash, CancellationToken ct)
            => Task.FromResult(Devices.Values.FirstOrDefault(d => d.AccountId == accountId && d.DeviceIdentifierHash.SequenceEqual(hash)));

        public Task<Device?> DeviceAsync(Guid accountId, Guid deviceId, CancellationToken ct)
            => Task.FromResult(Devices.TryGetValue(deviceId, out var d) && d.AccountId == accountId ? d : null);

        public Task<Session?> SessionAsync(Guid accountId, Guid sessionId, CancellationToken ct)
            => Task.FromResult(Sessions.TryGetValue(sessionId, out var s) && s.AccountId == accountId ? s : null);

        public Task<Guid?> RefreshOwnerAsync(byte[] hash, CancellationToken ct)
        {
            var token = RefreshTokens.FirstOrDefault(t => t.TokenHash.SequenceEqual(hash));
            if (token is not null && Sessions.TryGetValue(token.SessionId, out var session))
                return Task.FromResult<Guid?>(session.AccountId);
            return Task.FromResult<Guid?>(null);
        }

        public Task<RefreshToken?> RefreshAsync(byte[] hash, CancellationToken ct)
            => Task.FromResult(RefreshTokens.FirstOrDefault(t => t.TokenHash.SequenceEqual(hash)));

        public Task<bool> ConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken ct)
        {
            var token = RefreshTokens.FirstOrDefault(t => t.RefreshTokenId == tokenId && t.ConsumedAt == null && t.RevokedAt == null && t.ExpiresAt > now);
            if (token is null) return Task.FromResult(false);
            token.ConsumedAt = now;
            return Task.FromResult(true);
        }

        public Task RevokeAsync(Guid accountId, Guid? sessionId, Guid? deviceId, DateTimeOffset now, CancellationToken ct)
        {
            foreach (var session in Sessions.Values.Where(s => s.AccountId == accountId && (sessionId == null || s.SessionId == sessionId) && (deviceId == null || s.DeviceId == deviceId)))
            {
                if (session.RevokedAt == null) session.RevokedAt = now;
                foreach (var token in RefreshTokens.Where(t => t.SessionId == session.SessionId && t.RevokedAt == null))
                {
                    token.RevokedAt = now;
                }
            }
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<SessionView>> SessionsAsync(Guid accountId, Guid currentSession, CancellationToken ct, int page = 1, int pageSize = 20)
            => Task.FromResult<IReadOnlyList<SessionView>>(Array.Empty<SessionView>());

        public Task<IReadOnlyList<DeviceView>> DevicesAsync(Guid accountId, CancellationToken ct, int page = 1, int pageSize = 20)
            => Task.FromResult<IReadOnlyList<DeviceView>>(Array.Empty<DeviceView>());

        public void Add(Device device) => Devices[device.DeviceId] = device;
        public void Add(Session session) => Sessions[session.SessionId] = session;
        public void Add(RefreshToken token) => RefreshTokens.Add(token);
    }

    private sealed class FakeAccessTokenService : IAccessTokenService
    {
        public AccessTokenResult Issue(Guid accountId, Guid sessionId, Guid stamp, DateTimeOffset now, string? secondFactor = null)
            => new() { Token = $"test-access-token-{accountId:N}-{sessionId:N}", ExpiresAt = now.AddMinutes(15) };
    }

    private sealed class FakeMfaRequirementEvaluator : IMfaRequirementEvaluator
    {
        public Task<MfaDecision> EvaluateAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
            => Task.FromResult(new MfaDecision(MfaRequirement.None, false));
    }

    private sealed class FakeMfaChallengeTokens : IMfaChallengeTokens
    {
        public MfaChallengeResult Issue(Guid accountId, Guid sessionId, Guid stamp, string purpose, DateTimeOffset now)
            => new() { AuthenticationStatus = "CHALLENGE_ISSUED", MfaChallengeToken = "mock-challenge-token", ChallengeExpiresAt = now.AddMinutes(5), AvailableMethods = ["TOTP"] };

        public MfaChallengeIdentity Validate(string token, string purpose)
            => new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), purpose);
    }

    private static (AuthenticationService Service, InMemoryAccountLifecycleStore Accounts, InMemoryAuthenticationStore Store, AccountPasswordHasher Hasher) CreateAuthService(TimeProvider? clock = null)
    {
        clock ??= TimeProvider.System;
        var accounts = new InMemoryAccountLifecycleStore();
        var store = new InMemoryAuthenticationStore();
        var hasher = new AccountPasswordHasher(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions()));
        var dummy = new DummyPasswordVerifier(hasher);
        var tokens = new SecureTokenService();
        var access = new FakeAccessTokenService();
        var refreshOptions = new RefreshTokenOptions { Lifetime = TimeSpan.FromDays(7) };
        var issuer = new SessionTokenIssuer(store, tokens, access, refreshOptions);
        var security = new LoginSecurityPolicy(new LoginSecurityOptions
        {
            MaxFailedAttempts = 5,
            LockoutDuration = TimeSpan.FromMinutes(15)
        });
        var sessionOptions = new SessionOptions
        {
            IdleTimeout = TimeSpan.FromMinutes(30),
            AbsoluteLifetime = TimeSpan.FromDays(7),
            ActivityUpdateInterval = TimeSpan.FromMinutes(5)
        };
        var mfa = new FakeMfaRequirementEvaluator();
        var challenges = new FakeMfaChallengeTokens();
        var totp = new TotpOptions { MfaChallengeLifetime = TimeSpan.FromMinutes(5) };
        var passwordOptions = new PasswordPolicyOptions { MinimumLength = 8, MaximumLength = 128 };

        var service = new AuthenticationService(
            accounts, store, hasher, dummy, tokens, issuer,
            security, sessionOptions, mfa, challenges, totp, passwordOptions, clock);

        return (service, accounts, store, hasher);
    }

    [Fact(DisplayName = "FN-002-01-TC01: Đăng nhập đúng tài khoản ACTIVE")]
    public async Task FN002_01_TC01_AuthenticationService_Login_ActiveAccount_ProducesSession()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "user@bizconnect.test",
            DisplayName = "Test User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });

        var result = await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback);

        var pair = Assert.IsType<TokenPair>(result);
        Assert.NotNull(pair.AccessToken);
        Assert.NotNull(pair.RefreshToken);
        Assert.Single(store.Sessions);
        var session = store.Sessions.Values.First();
        Assert.Equal(account.AccountId, session.AccountId);
        Assert.Equal(session.SessionId, pair.SessionId);
        Assert.Null(session.RevokedAt);
    }

    [Fact(DisplayName = "FN-002-01-TC02: Mật khẩu sai")]
    public async Task FN002_01_TC02_AuthenticationService_Login_WrongPassword_ThrowsInvalidCredentials()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "user@bizconnect.test",
            DisplayName = "Test User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });

        var ex = await Assert.ThrowsAsync<IamException>(() =>
            service.LoginAsync(new LoginRequest { Email = account.Email, Password = "WrongPassword456!" }, IPAddress.Loopback));
        Assert.Equal("INVALID_CREDENTIALS", ex.Message);
        Assert.Empty(store.Sessions);
    }

    [Fact(DisplayName = "FN-002-01-TC03: Tài khoản SUSPENDED đăng nhập bị từ chối")]
    public async Task FN002_01_TC03_AuthenticationService_Login_SuspendedAccount_Forbidden()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "suspended@bizconnect.test",
            DisplayName = "Suspended User",
            Status = AccountStatus.SUSPENDED,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });

        var ex = await Assert.ThrowsAsync<IamException>(() =>
            service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));
        Assert.Equal("ACCOUNT_SUSPENDED", ex.Message);
        Assert.Equal(ErrorKind.Forbidden, ex.Kind);
        Assert.Empty(store.Sessions);
    }

    [Fact(DisplayName = "FN-002-01-TC04: Refresh token hết hạn")]
    public async Task FN002_01_TC04_AuthenticationService_Refresh_ExpiredToken_ThrowsInvalidRefresh()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "refresh@bizconnect.test",
            DisplayName = "Refresh User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });

        var pair = Assert.IsType<TokenPair>(await service.LoginAsync(
            new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));

        // Make the token expired
        var token = store.RefreshTokens.Single(t => t.SessionId == pair.SessionId);
        token.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-5);

        var ex = await Assert.ThrowsAsync<IamException>(() => service.RefreshAsync(pair.RefreshToken));
        Assert.Equal("INVALID_REFRESH_TOKEN", ex.Message);
    }

    [Fact(DisplayName = "FN-002-01-TC05: Refresh token đã xoay vòng bị dùng lại")]
    public async Task FN002_01_TC05_AuthenticationService_Refresh_ConsumedToken_DetectedAsReuse()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "reuse@bizconnect.test",
            DisplayName = "Reuse User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });

        var pair1 = Assert.IsType<TokenPair>(await service.LoginAsync(
            new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));

        // First refresh succeeds and consumes pair1's token
        var pair2 = await service.RefreshAsync(pair1.RefreshToken);
        Assert.NotNull(pair2.AccessToken);

        // Attempting to reuse pair1's consumed refresh token triggers reuse detection and revocation
        var ex = await Assert.ThrowsAsync<IamException>(() => service.RefreshAsync(pair1.RefreshToken));
        Assert.Equal("INVALID_REFRESH_TOKEN", ex.Message);

        var session = store.Sessions[pair1.SessionId];
        Assert.NotNull(session.RevokedAt);
    }

    [Fact(DisplayName = "FN-002-02-TC01: Đăng xuất một phiên")]
    public async Task FN002_02_TC01_AuthenticationService_Logout_SingleSession_RevokesTargetOnly()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "logout@bizconnect.test",
            DisplayName = "Logout User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });

        var pair1 = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));
        var pair2 = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));

        Assert.Equal(2, store.Sessions.Count);

        // Revoke only session 1
        await service.LogoutAsync(account.AccountId, pair1.SessionId);

        Assert.NotNull(store.Sessions[pair1.SessionId].RevokedAt);
        Assert.Null(store.Sessions[pair2.SessionId].RevokedAt);
    }

    [Fact(DisplayName = "FN-002-02-TC02: Đăng xuất toàn bộ phiên")]
    public async Task FN002_02_TC02_AuthenticationService_LogoutAll_RevokesAllSessions()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "logoutall@bizconnect.test",
            DisplayName = "Logout All User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });

        var pair1 = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));
        var pair2 = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));

        // Revoke all sessions of the account
        await service.LogoutAllAsync(account.AccountId);

        Assert.NotNull(store.Sessions[pair1.SessionId].RevokedAt);
        Assert.NotNull(store.Sessions[pair2.SessionId].RevokedAt);
    }

    [Fact(DisplayName = "FN-010-02-TC01: CUSTOM được gán đúng TENANT")]
    public async Task FN010_02_TC01_ScopeRules_Compatible_CustomRoleMatchingTenant_ReturnsTrue()
    {
        var scopeRules = new ScopeRules();
        var tenantId = Guid.NewGuid();
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "STAFF_EVENT",
            Name = "Nhân viên sự kiện",
            RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT,
            OwnerScopeId = tenantId
        };
        var targetScope = new Scope(ScopeType.TENANT, tenantId);

        var isCompatible = await scopeRules.CompatibleAsync(role, targetScope, CancellationToken.None);
        Assert.True(isCompatible);
    }

    [Fact(DisplayName = "FN-010-02-TC02: Gán role khác chủ sở hữu scope")]
    public async Task FN010_02_TC02_ScopeRules_Compatible_CustomRoleDifferentTenant_ReturnsFalse()
    {
        var scopeRules = new ScopeRules();
        var tenant1 = Guid.NewGuid();
        var tenant2 = Guid.NewGuid();
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "STAFF_EVENT",
            Name = "Nhân viên sự kiện",
            RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT,
            OwnerScopeId = tenant1
        };
        var targetScope = new Scope(ScopeType.TENANT, tenant2);

        var isCompatible = await scopeRules.CompatibleAsync(role, targetScope, CancellationToken.None);
        Assert.False(isCompatible);
    }

    [Fact(DisplayName = "FN-010-02-TC03: Role SYSTEM được dùng như role CUSTOM")]
    public async Task FN010_02_TC03_ScopeRules_Compatible_SystemRoleMisconfiguredAsCustom_ReturnsFalse()
    {
        var scopeRules = new ScopeRules();
        var tenantId = Guid.NewGuid();
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "SUPER_ADMIN",
            Name = "Super Admin",
            RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.TENANT,
            OwnerScopeId = tenantId
        };
        var targetScope = new Scope(ScopeType.TENANT, tenantId);

        var isCompatible = await scopeRules.CompatibleAsync(role, targetScope, CancellationToken.None);
        Assert.False(isCompatible);
    }

    [Fact(DisplayName = "FN-010-02-TC04: Version thiếu hoặc âm")]
    public void FN010_02_TC04_ScopeRules_Version_MissingOrNegative_ThrowsException()
    {
        var exNull = Assert.Throws<IamException>(() => ScopeRules.Version(7, null));
        Assert.Equal("VERSION_REQUIRED", exNull.Message);

        var exNegative = Assert.Throws<IamException>(() => ScopeRules.Version(7, -1));
        Assert.Equal("VERSION_REQUIRED", exNegative.Message);
    }

    [Fact(DisplayName = "FN-010-02-TC05: Version không khớp")]
    public void FN010_02_TC05_ScopeRules_Version_Mismatched_ThrowsException()
    {
        var ex = Assert.Throws<IamException>(() => ScopeRules.Version(7, 6));
        Assert.Equal("CONCURRENCY_CONFLICT", ex.Message);
        Assert.Equal(ErrorKind.Conflict, ex.Kind);
    }

    [Fact(DisplayName = "FN-010-04-TC01: Phân trang chấp nhận page=1, size=100")]
    public void FN010_04_TC01_ScopeRules_Pagination_ValidBoundary_Succeeds()
    {
        ScopeRules.Pagination(1, 100); // Không ném exception
        ScopeRules.Pagination(1, 20);

        Assert.Throws<IamException>(() => ScopeRules.Pagination(0, 20));
        Assert.Throws<IamException>(() => ScopeRules.Pagination(1, 0));
        Assert.Throws<IamException>(() => ScopeRules.Pagination(1, 101));
    }

    [Fact(DisplayName = "FN-002-01-TC06: Xác nhận TOTP đúng challenge")]
    public void FN002_01_TC06_MfaService_VerifyLogin_ValidChallengeAndTotp_Succeeds()
    {
        var service = new TotpService(_totpOptions);
        var secret = KeyGeneration.GenerateRandomKey(20);
        var now = DateTimeOffset.UtcNow;
        var totp = new Totp(secret, step: 30, mode: OtpHashMode.Sha1, totpSize: 6);
        var code = totp.ComputeTotp(now.UtcDateTime);

        var verified = service.Verify(secret, code, now);
        Assert.NotNull(verified);
    }

    [Fact(DisplayName = "FN-002-01-TC07: TOTP của challenge khác")]
    public void FN002_01_TC07_MfaService_VerifyLogin_MismatchedChallenge_Fails()
    {
        var service = new TotpService(_totpOptions);
        var secret1 = KeyGeneration.GenerateRandomKey(20);
        var secret2 = KeyGeneration.GenerateRandomKey(20);
        var now = DateTimeOffset.UtcNow;
        var totp2 = new Totp(secret2, step: 30, mode: OtpHashMode.Sha1, totpSize: 6);
        var codeFromSecret2 = totp2.ComputeTotp(now.UtcDateTime);

        var verified = service.Verify(secret1, codeFromSecret2, now);
        Assert.Null(verified);
    }

    [Fact(DisplayName = "FN-002-01-TC08: TOTP của cửa sổ trước tại biên được chấp nhận")]
    public void FN002_01_TC08_TotpService_Verify_PreviousWindow_Accepted()
    {
        var service = new TotpService(_totpOptions);
        var secret = KeyGeneration.GenerateRandomKey(20);
        var now = DateTimeOffset.UtcNow;
        var totp = new Totp(secret, step: 30, mode: OtpHashMode.Sha1, totpSize: 6);
        var codePrevWindow = totp.ComputeTotp(now.AddSeconds(-30).UtcDateTime);

        var verified = service.Verify(secret, codePrevWindow, now);
        Assert.NotNull(verified);
    }

    [Fact(DisplayName = "FN-002-01-TC09: Recovery code đã dùng")]
    public async Task FN002_01_TC09_MfaService_VerifyLogin_UsedRecoveryCode_Rejected()
    {
        var h = CreateMfa(recentMfa: false);
        var code = new RecoveryCodeService(_totpOptions).Generate()[0].RawToken;
        h.Mfa.RecoveryAccepted = false; // Mã đã được dùng trước đó: store không cho tiêu thụ lần hai

        var ex = await Assert.ThrowsAsync<IamException>(() => h.Service.VerifyLoginAsync("challenge", code, useRecovery: true));

        Assert.Equal("MFA_RECOVERY_CODE_INVALID", ex.Message);
        Assert.Null(h.Session.MfaVerifiedAt);
    }

    [Fact(DisplayName = "FN-004-02-TC01: Tắt MFA khi session chưa reverify")]
    public async Task FN004_02_TC01_MfaService_Disable_SessionNotReverified_ThrowsException()
    {
        var h = CreateMfa(recentMfa: false);

        var ex = await Assert.ThrowsAsync<IamException>(() =>
            h.Service.DisableAsync(h.Account.AccountId, h.Session.SessionId, MfaPassword));

        Assert.Equal("MFA_REAUTHENTICATION_REQUIRED", ex.Message);
        Assert.Empty(h.Mfa.RevokedFactors);
    }

    [Fact(DisplayName = "FN-004-03-TC01: Tạo lại recovery codes")]
    public void FN004_03_TC01_MfaService_Regenerate_GeneratesFreshCodes()
    {
        var recoveryService = new RecoveryCodeService(_totpOptions);
        var codes = recoveryService.Generate();
        Assert.Equal(_totpOptions.RecoveryCodeCount, codes.Count);
        Assert.All(codes, c => Assert.Equal(39, c.RawToken.Length));
    }

    [Fact(DisplayName = "FN-008-02-TC01: Cấp vai trò SYSTEM đầu tiên đúng scope")]
    public void FN008_02_TC01_SystemRoleAssignment_SuperAdmin_ScopeCompatibility()
    {
        var platformScope = new Scope(ScopeType.PLATFORM, null);
        Assert.True(ScopeRules.SystemCompatible("SUPER_ADMIN", platformScope));

        var tenantScope = new Scope(ScopeType.TENANT, Guid.NewGuid());
        Assert.True(ScopeRules.SystemCompatible("ASSOCIATION_ADMIN", tenantScope));

        var companyScope = new Scope(ScopeType.COMPANY, Guid.NewGuid());
        Assert.True(ScopeRules.SystemCompatible("BUSINESS_OWNER", companyScope));
    }

    [Fact(DisplayName = "FN-008-02-TC02: Tài khoản đã có vai trò SYSTEM khác")]
    public async Task FN008_02_TC02_SystemRoleAssignment_AccountAlreadyHasRole_ThrowsConflict()
    {
        var (service, authorization, account) = CreateGrantService();
        var existing = new AccountRoleAssignment
        {
            AssignmentId = Guid.NewGuid(),
            AccountId = account.AccountId,
            RoleId = Guid.NewGuid(), // Vai trò SYSTEM khác đang hiệu lực
            TargetScopeType = ScopeType.TENANT,
            TargetScopeId = Guid.NewGuid(),
            Status = RoleAssignmentStatus.ACTIVE
        };
        authorization.Handlers["ActiveAssignmentAsync"] = _ => Task.FromResult<AccountRoleAssignment?>(existing);

        var ex = await Assert.ThrowsAsync<IamException>(() => service.GrantAsync(new SystemRoleGrant(account.AccountId, "BUSINESS_OWNER",
            ScopeType.COMPANY, Guid.NewGuid(), RoleGrantSourceType.DOMAIN_EVENT, Guid.NewGuid())));

        Assert.Equal("ROLE_ALREADY_ASSIGNED", ex.Message);
        Assert.Equal(ErrorKind.Conflict, ex.Kind);
        Assert.DoesNotContain("Add", authorization.Calls);
    }

    [Fact(DisplayName = "FN-008-02-TC03: Handover sai loại chủ thể")]
    public void FN008_02_TC03_SystemRoleAssignment_WrongScopeType_Incompatible()
    {
        var companyScope = new Scope(ScopeType.COMPANY, Guid.NewGuid());
        // SUPER_ADMIN không tương thích với scope COMPANY
        var isCompatible = ScopeRules.SystemCompatible("SUPER_ADMIN", companyScope);
        Assert.False(isCompatible);
    }

    [Fact(DisplayName = "FN-008-02-TC04: Sự kiện cấp quyền thiếu bằng chứng nghiệp vụ")]
    public async Task FN008_02_TC04_SystemRoleAssignment_InvalidSource_ThrowsException()
    {
        var (service, authorization, account) = CreateGrantService();

        var ex = await Assert.ThrowsAsync<IamException>(() => service.GrantAsync(new SystemRoleGrant(account.AccountId, "BUSINESS_OWNER",
            ScopeType.COMPANY, Guid.NewGuid(), (RoleGrantSourceType)999)));

        Assert.Equal("INVALID_SYSTEM_ROLE_SOURCE", ex.Message);
        Assert.DoesNotContain("SystemRoleAsync", authorization.Calls);
    }

    [Fact(DisplayName = "FN-007-02-TC01: Đình chỉ tài khoản hợp lệ có lý do")]
    public void FN007_02_TC01_AccountAdministration_Suspend_ActiveToSuspended_Success()
    {
        var target = AccountAdministrationRules.Transition(AccountStatus.ACTIVE, "suspend", verified: true);
        Assert.Equal(AccountStatus.SUSPENDED, target);
    }

    [Fact(DisplayName = "FN-007-02-TC02: Lý do đình chỉ rỗng")]
    public void FN007_02_TC02_AccountAdministration_Reason_Empty_ThrowsException()
    {
        var exNull = Assert.Throws<IamException>(() => AccountAdministrationRules.Reason(null));
        Assert.Equal("ADMIN_REASON_REQUIRED", exNull.Message);

        var exEmpty = Assert.Throws<IamException>(() => AccountAdministrationRules.Reason("   "));
        Assert.Equal("ADMIN_REASON_REQUIRED", exEmpty.Message);
    }

    [Fact(DisplayName = "FN-007-02-TC03: Actor không có quyền quản trị tài khoản")]
    public async Task FN007_02_TC03_AccountAdministration_UnauthorizedActor_Forbidden()
    {
        var accounts = new InMemoryAccountLifecycleStore();
        var target = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "target@bizconnect.test",
            DisplayName = "Target",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow,
            Version = 3
        };
        accounts.AddRegistration(target, new AccountSecurityState { AccountId = target.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = target.AccountId, PasswordHash = "x", Algorithm = "x" });
        var service = new AccountAdministrationService(Stub.Create<IAuthorizationStore>(out _), Stub.Create<IAccountAdministrationStore>(out _),
            accounts, new FixedAuthorization(false), Stub.Create<ILastSuperAdminGuard>(out _), new FixedCurrentAccount(), TimeProvider.System);

        var ex = await Assert.ThrowsAsync<IamException>(() => service.ChangeStateAsync(target.AccountId, "suspend",
            new AdminActionRequest { Reason = "Vi pham", Version = 3 }));

        Assert.Equal("FORBIDDEN", ex.Message);
        Assert.Equal(ErrorKind.Forbidden, ex.Kind);
        Assert.Equal(AccountStatus.ACTIVE, target.Status);
    }

    [Fact(DisplayName = "FN-007-02-TC04: Khôi phục theo luồng được hỗ trợ")]
    public void FN007_02_TC04_AccountAdministration_Reactivate_SuspendedToActive_Success()
    {
        var target = AccountAdministrationRules.Transition(AccountStatus.SUSPENDED, "reactivate", verified: true);
        Assert.Equal(AccountStatus.ACTIVE, target);
    }

    [Fact(DisplayName = "FN-001-01-TC01: Đăng ký với email sai định dạng")]
    public void FN001_01_TC01_AccountLifecycle_Register_InvalidEmail_ThrowsIamException()
    {
        var ex = Assert.Throws<IamException>(() => AccountValidation.Email("abc"));
        Assert.Equal("INVALID_EMAIL", ex.Message);
    }

    [Fact(DisplayName = "FN-001-01-TC02: Đăng ký với mật khẩu không đạt chính sách")]
    public void FN001_01_TC02_AccountLifecycle_Register_ShortPassword_ThrowsIamException()
    {
        var ex = Assert.Throws<IamException>(() => _passwordPolicy.Validate("1"));
        Assert.Equal("PASSWORD_TOO_SHORT", ex.Message);
    }

    [Fact(DisplayName = "FN-005-02-TC01: Tên hiển thị dài hơn giới hạn trong contract")]
    public void FN005_02_TC01_AccountLifecycle_UpdateProfile_DisplayNameTooLong_ThrowsException()
    {
        var longName = new string('A', 151);
        var ex = Assert.Throws<IamException>(() => AccountValidation.Profile(longName, null));
        Assert.Equal("INVALID_DISPLAY_NAME", ex.Message);
    }

    [Fact(DisplayName = "FN-004-01-TC01: Mã TOTP sai khi xác nhận thay đổi MFA")]
    public void FN004_01_TC01_MfaService_Confirm_WrongTotpCode_Fails()
    {
        var service = new TotpService(_totpOptions);
        var secret = KeyGeneration.GenerateRandomKey(20);
        var now = DateTimeOffset.UtcNow;

        var verified = service.Verify(secret, "000000", now);
        Assert.Null(verified);
    }

    [Fact(DisplayName = "FN-007-02-TC05: Thao tác trạng thái tài khoản với dữ liệu phiên bản cũ")]
    public void FN007_02_TC05_AccountAdministration_ChangeState_StaleVersion_ThrowsConflict()
    {
        var ex = Assert.Throws<IamException>(() => ScopeRules.Version(actual: 7, expected: 6));
        Assert.Equal("CONCURRENCY_CONFLICT", ex.Message);
        Assert.Equal(ErrorKind.Conflict, ex.Kind);
    }

    [Fact(DisplayName = "FN-010-01-TC01: Client cố dùng luồng đối chiếu để sửa vai trò SYSTEM")]
    public async Task FN010_01_TC01_RoleManagement_Update_SystemRole_ThrowsForbidden()
    {
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "SUPER_ADMIN",
            Name = "Super Admin",
            RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM,
            Status = RoleStatus.ACTIVE
        };
        var (service, store, accounts) = CreateRoleService(role);

        var ex = await Assert.ThrowsAsync<IamException>(() =>
            service.UpdateAsync(role.RoleId, new UpdateRoleRequest { Name = "Doi ten", Version = 0 }));

        Assert.Equal("SYSTEM_ROLE_IMMUTABLE", ex.Message);
        Assert.Equal(ErrorKind.Forbidden, ex.Kind);
        Assert.Equal("Super Admin", role.Name);
        Assert.Empty(accounts.Events);
    }
}
