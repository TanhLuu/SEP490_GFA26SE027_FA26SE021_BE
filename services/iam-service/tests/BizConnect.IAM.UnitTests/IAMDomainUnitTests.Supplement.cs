using System.Net;
using System.Reflection;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Security;
using Microsoft.AspNetCore.Identity;
using OtpNet;
using Xunit;

namespace BizConnect.IAM.UnitTests;

// Bổ sung Report 5: hạ tầng giả lập để gọi service thật và các ca Normal/Abnormal/Boundary còn thiếu.
public partial class IAMDomainUnitTests
{
    /// <summary>Stub sinh tự động cho interface: chạy TransactionAsync, trả mặc định cho phần còn lại, ghi tên method đã gọi.</summary>
    public class Stub : DispatchProxy
    {
        public Dictionary<string, Func<object?[]?, object?>> Handlers { get; } = new();
        public List<string> Calls { get; } = new();

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Calls.Add(method!.Name);
            if (Handlers.TryGetValue(method.Name, out var handler)) return handler(args);
            if (method.Name == "TransactionAsync") return ((Delegate)args![0]!).DynamicInvoke(args[1]);
            var type = method.ReturnType;
            if (type == typeof(void)) return null;
            if (type == typeof(Task)) return Task.CompletedTask;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Task<>))
            {
                var inner = type.GetGenericArguments()[0];
                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(inner)
                    .Invoke(null, [inner.IsValueType ? Activator.CreateInstance(inner) : null]);
            }
            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }

        public static T Create<T>(out Stub stub) where T : class
        {
            var proxy = Create<T, Stub>();
            stub = (Stub)(object)proxy;
            return proxy;
        }
    }

    private sealed class FixedAuthorization(bool allowed) : IScopedAuthorizationService
    {
        public Task<AuthorizationDecision> AuthorizeAsync(Guid accountId, Guid sessionId, string permission, Scope scope, CancellationToken ct = default)
            => Task.FromResult(new AuthorizationDecision(allowed, allowed ? "ALLOWED" : "DENIED"));
        public Task<EffectivePermissions> EffectiveAsync(Guid accountId, Guid sessionId, Scope scope, CancellationToken ct = default)
            => throw new NotSupportedException();
    }

    private sealed class FixedCurrentAccount : ICurrentAccount
    {
        public bool IsAuthenticated => true;
        public Guid AccountId { get; } = Guid.NewGuid();
        public Guid SessionId { get; } = Guid.NewGuid();
    }

    private static (RoleManagementService Service, Stub Store, InMemoryAccountLifecycleStore Accounts) CreateRoleService(Role role, bool allowed = true)
    {
        var store = Stub.Create<IAuthorizationStore>(out var stub);
        stub.Handlers["RoleAsync"] = _ => Task.FromResult<Role?>(role);
        var accounts = new InMemoryAccountLifecycleStore();
        return (new RoleManagementService(store, accounts, new FixedAuthorization(allowed), new FixedCurrentAccount(), new ScopeRules(), TimeProvider.System), stub, accounts);
    }

    private static (SystemRoleAssignmentService Service, Stub Store, Account Account) CreateGrantService()
    {
        var store = Stub.Create<IAuthorizationStore>(out var stub);
        stub.Handlers["SystemRoleAsync"] = _ => Task.FromResult<Role?>(new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "BUSINESS_OWNER",
            Name = "Business Owner",
            RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM,
            Status = RoleStatus.ACTIVE
        });
        var accounts = new InMemoryAccountLifecycleStore();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "owner@bizconnect.test",
            DisplayName = "Owner",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account, new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = "x", Algorithm = "x" });
        return (new SystemRoleAssignmentService(store, accounts, TimeProvider.System, Stub.Create<ILastSuperAdminGuard>(out _)), stub, account);
    }

    private const string MfaPassword = "CorrectPassword123!";

    private sealed class FakeMfaStore : IMfaStore
    {
        public MfaFactor? Active { get; set; }
        public MfaFactor? PendingFactor { get; set; }
        public bool RecoveryAccepted { get; set; } = true;
        public List<Guid> RevokedFactors { get; } = new();
        public List<Guid> ExpiredCodeFactors { get; } = new();
        public List<MfaRecoveryCode> Codes { get; } = new();
        public Task<MfaFactor?> ActiveAsync(Guid accountId, CancellationToken ct) => Task.FromResult(Active);
        public Task<MfaFactor?> PendingAsync(Guid accountId, Guid factorId, CancellationToken ct) =>
            Task.FromResult(PendingFactor?.FactorId == factorId ? PendingFactor : null);
        public Task RevokePendingAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.CompletedTask;
        public Task<bool> AcceptStepAsync(Guid factorId, MfaFactorStatus status, DateTimeOffset step, DateTimeOffset now, CancellationToken ct) => Task.FromResult(true);
        public Task RevokeFactorAsync(Guid factorId, DateTimeOffset now, CancellationToken ct) { RevokedFactors.Add(factorId); return Task.CompletedTask; }
        public Task ExpireCodesAsync(Guid factorId, DateTimeOffset now, CancellationToken ct) { ExpiredCodeFactors.Add(factorId); return Task.CompletedTask; }
        public Task<bool> ConsumeRecoveryAsync(Guid factorId, byte[] hash, DateTimeOffset now, CancellationToken ct) => Task.FromResult(RecoveryAccepted);
        public Task<int> RemainingAsync(Guid factorId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Codes.Count);
        public Task<bool> PromoteAsync(Guid accountId, Guid sessionId, DateTimeOffset now, DateTimeOffset idle, DateTimeOffset absolute, CancellationToken ct) => Task.FromResult(true);
        public Task RevokeOtherSessionsAsync(Guid accountId, Guid keepSessionId, DateTimeOffset now, CancellationToken ct) => Task.CompletedTask;
        public void Add(MfaFactor factor) { }
        public void Add(MfaRecoveryCode code) => Codes.Add(code);
    }

    private sealed class PlainSecretProtector(byte[] secret) : IMfaSecretProtector
    {
        public ProtectedMfaSecret Encrypt(Guid factorId, Guid accountId, byte[] value) => throw new NotSupportedException();
        public byte[] Decrypt(Guid factorId, Guid accountId, byte[] ciphertext, string keyVersion) => (byte[])secret.Clone();
    }

    private sealed class FixedChallengeTokens(MfaChallengeIdentity identity) : IMfaChallengeTokens
    {
        public MfaChallengeResult Issue(Guid accountId, Guid sessionId, Guid stamp, string purpose, DateTimeOffset now) => throw new NotSupportedException();
        public MfaChallengeIdentity Validate(string token, string purpose) => identity with { Purpose = purpose };
    }

    private sealed record MfaHarness(MfaService Service, FakeMfaStore Mfa, InMemoryAccountLifecycleStore Accounts, Account Account, Session Session, byte[] Secret);

    private MfaHarness CreateMfa(bool recentMfa, bool active = true)
    {
        var now = DateTimeOffset.UtcNow;
        var accounts = new InMemoryAccountLifecycleStore();
        var authentication = new InMemoryAuthenticationStore();
        var hasher = new AccountPasswordHasher(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions()));
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "mfa@bizconnect.test",
            DisplayName = "MFA User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = now.AddDays(-1)
        };
        var state = new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() };
        accounts.AddRegistration(account, state, new PasswordCredential
        {
            AccountId = account.AccountId,
            PasswordHash = hasher.HashPassword(MfaPassword),
            Algorithm = hasher.Algorithm
        });
        var session = new Session
        {
            SessionId = Guid.NewGuid(),
            AccountId = account.AccountId,
            CreatedAt = now.AddMinutes(-5),
            LastSeenAt = now,
            IdleExpiresAt = now.AddMinutes(30),
            AbsoluteExpiresAt = now.AddDays(1),
            MfaVerifiedAt = recentMfa ? now.AddMinutes(-1) : null
        };
        authentication.Add(session);
        var secret = KeyGeneration.GenerateRandomKey(20);
        var mfa = new FakeMfaStore();
        if (active) mfa.Active = new MfaFactor
        {
            FactorId = Guid.NewGuid(),
            AccountId = account.AccountId,
            SecretCiphertext = [1],
            EncryptionKeyVersion = "v1",
            Status = MfaFactorStatus.ACTIVE,
            CreatedAt = now.AddDays(-10)
        };
        var issuer = new SessionTokenIssuer(authentication, new SecureTokenService(), new FakeAccessTokenService(), new RefreshTokenOptions { Lifetime = TimeSpan.FromDays(7) });
        var service = new MfaService(accounts, authentication, mfa, new FakeMfaRequirementEvaluator(), new PlainSecretProtector(secret),
            new TotpService(_totpOptions), new RecoveryCodeService(_totpOptions),
            new FixedChallengeTokens(new MfaChallengeIdentity(account.AccountId, session.SessionId, state.SecurityStamp, "MFA_VERIFY")),
            issuer, hasher, new PasswordPolicyOptions { MinimumLength = 8, MaximumLength = 128 }, _totpOptions,
            new SessionOptions { IdleTimeout = TimeSpan.FromMinutes(30), AbsoluteLifetime = TimeSpan.FromDays(7), ActivityUpdateInterval = TimeSpan.FromMinutes(5) },
            TimeProvider.System);
        return new MfaHarness(service, mfa, accounts, account, session, secret);
    }

    private static string CurrentTotp(byte[] secret) =>
        new Totp(secret, step: 30, mode: OtpHashMode.Sha1, totpSize: 6).ComputeTotp(DateTime.UtcNow);

    private AccountLifecycleService CreateLifecycle(InMemoryAccountLifecycleStore store, out Stub sender)
    {
        var messages = Stub.Create<IAccountActionMessageSender>(out sender);
        return new AccountLifecycleService(store, new AccountPasswordHasher(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions())),
            new SecureTokenService(), messages, _passwordPolicy, new AccountActionTokenOptions(), TimeProvider.System);
    }

    [Fact(DisplayName = "FN-001-01-TC05: Đăng ký hợp lệ chờ xác minh email")]
    public async Task FN001_01_TC05_AccountLifecycle_Register_Valid_PendingVerification()
    {
        var store = new InMemoryAccountLifecycleStore();
        var service = CreateLifecycle(store, out var sender);

        var result = await service.RegisterAsync(new RegisterRequest { Email = "new.owner@bizconnect.test", Password = "StrongPass#2026", DisplayName = "Chu doanh nghiep" });

        var account = store.Accounts[result.AccountId];
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, account.Status);
        Assert.Null(account.EmailVerifiedAt);
        Assert.Contains(store.Events, e => e.EventType == "AccountRegistered");
        Assert.Contains("SendAsync", sender.Calls);
    }

    [Fact(DisplayName = "FN-001-01-TC06: Đăng ký trùng email đã có")]
    public async Task FN001_01_TC06_AccountLifecycle_Register_DuplicateEmail_Throws()
    {
        var store = new InMemoryAccountLifecycleStore();
        var existing = new Account { AccountId = Guid.NewGuid(), Email = "dup@bizconnect.test", DisplayName = "Da co", Status = AccountStatus.ACTIVE };
        store.AddRegistration(existing, new AccountSecurityState { AccountId = existing.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = existing.AccountId, PasswordHash = "x", Algorithm = "x" });
        var service = CreateLifecycle(store, out var sender);

        var ex = await Assert.ThrowsAsync<IamException>(() => service.RegisterAsync(
            new RegisterRequest { Email = "dup@bizconnect.test", Password = "StrongPass#2026", DisplayName = "Nguoi moi" }));

        Assert.Equal("EMAIL_ALREADY_REGISTERED", ex.Message);
        Assert.Single(store.Accounts);
        Assert.DoesNotContain("SendAsync", sender.Calls);
    }

    [Fact(DisplayName = "FN-002-02-TC03: Đăng xuất phiên của tài khoản khác")]
    public async Task FN002_02_TC03_AuthenticationService_Logout_OtherAccountSession_Untouched()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "victim@bizconnect.test",
            DisplayName = "Victim",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account, new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });
        var pair = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));

        var ex = await Assert.ThrowsAsync<IamException>(() => service.LogoutAsync(Guid.NewGuid(), pair.SessionId));

        Assert.Equal("RESOURCE_NOT_FOUND", ex.Message);
        Assert.Null(store.Sessions[pair.SessionId].RevokedAt);
    }

    [Fact(DisplayName = "FN-004-01-TC02: Xác nhận MFA bằng TOTP đúng")]
    public async Task FN004_01_TC02_MfaService_Confirm_ValidTotp_EnablesAndIssuesRecoveryCodes()
    {
        var h = CreateMfa(recentMfa: false, active: false);
        h.Mfa.PendingFactor = new MfaFactor
        {
            FactorId = Guid.NewGuid(),
            AccountId = h.Account.AccountId,
            SecretCiphertext = [1],
            EncryptionKeyVersion = "v1",
            Status = MfaFactorStatus.PENDING,
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-1)
        };

        var result = await h.Service.ConfirmAsync(h.Account.AccountId, h.Session.SessionId, h.Mfa.PendingFactor.FactorId, CurrentTotp(h.Secret));

        Assert.Equal(_totpOptions.RecoveryCodeCount, result.RecoveryCodes.Count);
        Assert.True(result.RequiresReauthentication);
        Assert.Equal(_totpOptions.RecoveryCodeCount, h.Mfa.Codes.Count);
        Assert.Contains(h.Accounts.Events, e => e.EventType == "MfaEnabled");
    }

    [Fact(DisplayName = "FN-004-02-TC02: Tắt MFA sau khi đã xác minh lại")]
    public async Task FN004_02_TC02_MfaService_Disable_RecentMfaAndPassword_RevokesFactor()
    {
        var h = CreateMfa(recentMfa: true);

        await h.Service.DisableAsync(h.Account.AccountId, h.Session.SessionId, MfaPassword);

        Assert.Equal([h.Mfa.Active!.FactorId], h.Mfa.RevokedFactors);
        Assert.Contains(h.Accounts.Events, e => e.EventType == "MfaDisabled");
    }

    [Fact(DisplayName = "FN-004-03-TC02: Tạo lại mã khôi phục với mật khẩu sai")]
    public async Task FN004_03_TC02_MfaService_Regenerate_WrongPassword_Throws()
    {
        var h = CreateMfa(recentMfa: true);

        var ex = await Assert.ThrowsAsync<IamException>(() =>
            h.Service.RegenerateAsync(h.Account.AccountId, h.Session.SessionId, "WrongPassword456!"));

        Assert.Equal("CURRENT_PASSWORD_INVALID", ex.Message);
        Assert.Empty(h.Mfa.ExpiredCodeFactors);
        Assert.Empty(h.Mfa.Codes);
    }

    [Fact(DisplayName = "FN-005-02-TC06: Cập nhật tên hiển thị và số điện thoại hợp lệ")]
    public async Task FN005_02_TC06_AccountLifecycle_UpdateProfile_Valid_Updates()
    {
        var store = new InMemoryAccountLifecycleStore();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "me@bizconnect.test",
            DisplayName = "Ten cu",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        store.AddRegistration(account, new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = "x", Algorithm = "x" });
        var service = CreateLifecycle(store, out _);

        await service.UpdateMyProfileAsync(account.AccountId, new UpdateProfileRequest { DisplayName = "Nguyen Van A", Phone = "0912345678" });

        Assert.Equal("Nguyen Van A", account.DisplayName);
        Assert.Equal("0912345678", account.Phone);
        Assert.Equal(AccountStatus.ACTIVE, account.Status);
    }

    [Fact(DisplayName = "FN-010-01-TC02: AA đổi tên vai trò CUSTOM đúng version")]
    public async Task FN010_01_TC02_RoleManagement_Update_CustomRole_Updated()
    {
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "KE_TOAN",
            Name = "Ke toan",
            RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT,
            OwnerScopeId = Guid.NewGuid(),
            Status = RoleStatus.ACTIVE,
            Version = 2
        };
        var (service, store, accounts) = CreateRoleService(role);

        var view = await service.UpdateAsync(role.RoleId, new UpdateRoleRequest { Name = "Ke toan truong", Description = "Quan ly hoi phi", Version = 2 });

        Assert.Equal("Ke toan truong", role.Name);
        Assert.Equal(3, view.Version);
        Assert.Contains(accounts.Events, e => e.EventType == "CustomRoleUpdated");
    }

    [Fact(DisplayName = "FN-010-04-TC05: Xem vai trò SYSTEM ở chế độ chỉ đọc")]
    public async Task FN010_04_TC05_RoleManagement_Get_SystemRole_ReadOnlyAllowed()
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

        var view = await service.GetAsync(role.RoleId);

        Assert.Equal("SUPER_ADMIN", view.Code);
    }

    [Fact(DisplayName = "FN-010-04-TC06: Actor không có quyền đọc vai trò")]
    public async Task FN010_04_TC06_RoleManagement_Get_WithoutReadPermission_HiddenAsNotFound()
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
        var (service, store, accounts) = CreateRoleService(role, allowed: false);

        var ex = await Assert.ThrowsAsync<IamException>(() => service.GetAsync(role.RoleId));

        Assert.Equal("RESOURCE_NOT_FOUND", ex.Message);
    }

    // --- Nâng độ phủ nhánh ≥80%: FN-007-02, FN-002-01, FN-004-01 ---

    [Fact(DisplayName = "FN-007-02-TC09: Ma trận chuyển trạng thái tài khoản theo thao tác quản trị")]
    public void FN007_02_TC09_AccountAdministrationRules_Transition_Matrix()
    {
        Assert.Equal(AccountStatus.DEACTIVATED, AccountAdministrationRules.Transition(AccountStatus.ACTIVE, "deactivate", true));
        Assert.Equal(AccountStatus.DEACTIVATED, AccountAdministrationRules.Transition(AccountStatus.SUSPENDED, "deactivate", true));
        Assert.Equal(AccountStatus.DEACTIVATED, AccountAdministrationRules.Transition(AccountStatus.PENDING_VERIFICATION, "deactivate", false));
        Assert.Equal(AccountStatus.ACTIVE, AccountAdministrationRules.Transition(AccountStatus.DEACTIVATED, "reactivate", true));
    }

    [Fact(DisplayName = "FN-007-02-TC10: Kích hoạt lại tài khoản chưa xác minh, thao tác lặp hoặc không hỗ trợ")]
    public void FN007_02_TC10_AccountAdministrationRules_Transition_Invalid_Throws()
    {
        Assert.Equal("ACCOUNT_NOT_VERIFIED", Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.SUSPENDED, "reactivate", false)).Message);
        var conflict = Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.SUSPENDED, "suspend", true));
        Assert.Equal("INVALID_ACCOUNT_STATE_TRANSITION", conflict.Message);
        Assert.Equal(ErrorKind.Conflict, conflict.Kind);
        Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.ACTIVE, "delete", true));
        Assert.Throws<IamException>(() => AccountAdministrationRules.Transition(AccountStatus.DEACTIVATED, "deactivate", true));
    }

    [Fact(DisplayName = "FN-007-02-TC11: Lý do quản trị hợp lệ được chuẩn hóa")]
    public void FN007_02_TC11_AccountAdministrationRules_Reason_Valid_Trimmed()
    {
        Assert.Equal("Vi pham dieu khoan", AccountAdministrationRules.Reason("  Vi pham dieu khoan  "));
    }

    [Fact(DisplayName = "FN-002-01-TC17: Mã TOTP rỗng, sai độ dài hoặc chứa ký tự không phải số")]
    public void FN002_01_TC17_TotpService_Verify_MalformedCode_ReturnsNull()
    {
        var service = new TotpService(_totpOptions);
        var secret = KeyGeneration.GenerateRandomKey(20);

        Assert.Null(service.Verify(secret, null!, DateTimeOffset.UtcNow));
        Assert.Null(service.Verify(secret, "12345", DateTimeOffset.UtcNow));
        Assert.Null(service.Verify(secret, "12a456", DateTimeOffset.UtcNow));
    }

    [Fact(DisplayName = "FN-004-01-TC03: Mã TOTP của cửa sổ kế tiếp được chấp nhận, quá hai cửa sổ bị từ chối")]
    public void FN004_01_TC03_TotpService_Verify_WindowBoundaries()
    {
        var service = new TotpService(_totpOptions);
        var secret = KeyGeneration.GenerateRandomKey(20);
        var now = DateTimeOffset.UtcNow;
        var totp = new Totp(secret, step: 30, mode: OtpHashMode.Sha1, totpSize: 6);

        Assert.NotNull(service.Verify(secret, totp.ComputeTotp(now.AddSeconds(30).UtcDateTime), now));
        Assert.Null(service.Verify(secret, totp.ComputeTotp(now.AddSeconds(-90).UtcDateTime), now));
    }

    // --- Các Function trước đây chưa có ca unit: FN-003-02, FN-006-02, FN-010-03 ---

    private (AccountLifecycleService Service, InMemoryAccountLifecycleStore Store, Account Account, AccountPasswordHasher Hasher) ChangePasswordFixture()
    {
        var store = new InMemoryAccountLifecycleStore();
        var hasher = new AccountPasswordHasher(Microsoft.Extensions.Options.Options.Create(new PasswordHasherOptions()));
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "pw@bizconnect.test",
            DisplayName = "PW User",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        store.AddRegistration(account, new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("OldPass#2026"), Algorithm = hasher.Algorithm, CredentialVersion = 1 });
        var service = new AccountLifecycleService(store, hasher, new SecureTokenService(), Stub.Create<IAccountActionMessageSender>(out _),
            _passwordPolicy, new AccountActionTokenOptions(), TimeProvider.System);
        return (service, store, account, hasher);
    }

    [Fact(DisplayName = "FN-003-02-TC05: Đổi mật khẩu đúng mật khẩu hiện tại")]
    public async Task FN003_02_TC05_AccountLifecycle_ChangePassword_Valid_ReplacesCredential()
    {
        var (service, store, account, hasher) = ChangePasswordFixture();
        var stamp = store.SecurityStates[account.AccountId].SecurityStamp;

        await service.ChangePasswordAsync(account.AccountId, new ChangePasswordRequest { CurrentPassword = "OldPass#2026", NewPassword = "NewPass#2027" });

        var credential = store.Credentials[account.AccountId];
        Assert.NotEqual(PasswordVerification.Failed, hasher.Verify(credential.PasswordHash, "NewPass#2027"));
        Assert.Equal(PasswordVerification.Failed, hasher.Verify(credential.PasswordHash, "OldPass#2026"));
        Assert.Equal(2, credential.CredentialVersion);
        Assert.NotEqual(stamp, store.SecurityStates[account.AccountId].SecurityStamp);
    }

    [Fact(DisplayName = "FN-003-02-TC06: Đổi mật khẩu với mật khẩu hiện tại sai")]
    public async Task FN003_02_TC06_AccountLifecycle_ChangePassword_WrongCurrent_Throws()
    {
        var (service, store, account, hasher) = ChangePasswordFixture();

        var ex = await Assert.ThrowsAsync<IamException>(() => service.ChangePasswordAsync(account.AccountId,
            new ChangePasswordRequest { CurrentPassword = "WrongPass#2026", NewPassword = "NewPass#2027" }));

        Assert.Equal("CURRENT_PASSWORD_INVALID", ex.Message);
        Assert.Equal(1, store.Credentials[account.AccountId].CredentialVersion);
    }

    [Fact(DisplayName = "FN-003-02-TC07: Mật khẩu mới trùng mật khẩu hiện tại")]
    public async Task FN003_02_TC07_AccountLifecycle_ChangePassword_SamePassword_Throws()
    {
        var (service, store, account, hasher) = ChangePasswordFixture();

        var ex = await Assert.ThrowsAsync<IamException>(() => service.ChangePasswordAsync(account.AccountId,
            new ChangePasswordRequest { CurrentPassword = "OldPass#2026", NewPassword = "OldPass#2026" }));

        Assert.Equal("PASSWORD_UNCHANGED", ex.Message);
    }

    [Fact(DisplayName = "FN-006-02-TC03: Thu hồi một phiên của chính mình")]
    public async Task FN006_02_TC03_AuthenticationService_RevokeSession_Own_RevokesOnlyTarget()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "devices@bizconnect.test",
            DisplayName = "Devices",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account, new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });
        var s1 = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));
        var s2 = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));

        await service.RevokeSessionAsync(account.AccountId, s1.SessionId);

        Assert.NotNull(store.Sessions[s1.SessionId].RevokedAt);
        Assert.Null(store.Sessions[s2.SessionId].RevokedAt);
    }

    [Fact(DisplayName = "FN-006-02-TC04: Thu hồi phiên thuộc tài khoản khác")]
    public async Task FN006_02_TC04_AuthenticationService_RevokeSession_OtherAccount_Throws()
    {
        var (service, accounts, store, hasher) = CreateAuthService();
        var account = new Account
        {
            AccountId = Guid.NewGuid(),
            Email = "owner2@bizconnect.test",
            DisplayName = "Owner",
            Status = AccountStatus.ACTIVE,
            EmailVerifiedAt = DateTimeOffset.UtcNow
        };
        accounts.AddRegistration(account, new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid() },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = hasher.HashPassword("CorrectPassword123!"), Algorithm = hasher.Algorithm });
        var s1 = Assert.IsType<TokenPair>(await service.LoginAsync(new LoginRequest { Email = account.Email, Password = "CorrectPassword123!" }, IPAddress.Loopback));

        var ex = await Assert.ThrowsAsync<IamException>(() => service.RevokeSessionAsync(Guid.NewGuid(), s1.SessionId));

        Assert.Equal("RESOURCE_NOT_FOUND", ex.Message);
        Assert.Null(store.Sessions[s1.SessionId].RevokedAt);
    }

    [Fact(DisplayName = "FN-010-03-TC02: Ngừng vai trò CUSTOM đúng version")]
    public async Task FN010_03_TC02_RoleManagement_SetActive_DeactivateCustom_Inactive()
    {
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "THU_KY",
            Name = "Thu ky",
            RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT,
            OwnerScopeId = Guid.NewGuid(),
            Status = RoleStatus.ACTIVE,
            Version = 4
        };
        var (service, store, accounts) = CreateRoleService(role);

        await service.SetActiveAsync(role.RoleId, new VersionRequest { Version = 4 }, active: false);

        Assert.Equal(RoleStatus.INACTIVE, role.Status);
    }

    [Fact(DisplayName = "FN-010-03-TC03: Ngừng vai trò SYSTEM")]
    public async Task FN010_03_TC03_RoleManagement_SetActive_SystemRole_Throws()
    {
        var role = new Role
        {
            RoleId = Guid.NewGuid(),
            Code = "ASSOCIATION_ADMIN",
            Name = "Association Admin",
            RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM,
            Status = RoleStatus.ACTIVE
        };
        var (service, store, accounts) = CreateRoleService(role);

        var ex = await Assert.ThrowsAsync<IamException>(() => service.SetActiveAsync(role.RoleId, new VersionRequest { Version = 0 }, active: false));

        Assert.Equal("SYSTEM_ROLE_IMMUTABLE", ex.Message);
        Assert.Equal(RoleStatus.ACTIVE, role.Status);
    }
}
