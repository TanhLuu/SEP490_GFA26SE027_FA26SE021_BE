using System.Text;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Integration;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;

namespace BizConnect.IAM.UnitTests;

/// <summary>Fixed test time: every case runs at T0 so expiry and lockout checks are deterministic.</summary>
public sealed class FixedClock(DateTimeOffset now) : TimeProvider
{
    public static readonly DateTimeOffset T0 = new(2026, 10, 31, 3, 0, 0, TimeSpan.Zero);
    public DateTimeOffset Now { get; set; } = now;
    public FixedClock() : this(T0) { }
    public override DateTimeOffset GetUtcNow() => Now;
}

/// <summary>Readable, reversible-free hash: "H:" + password. Enough to test credential rules without PBKDF2 cost.</summary>
public sealed class FakePasswordHasher : IPasswordHasher
{
    public string Algorithm => "fake";
    public string HashPassword(string password) => "H:" + password;
    public PasswordVerification Verify(string storedHash, string providedPassword)
        => storedHash == "H:" + providedPassword ? PasswordVerification.Success : PasswordVerification.Failed;
}

public sealed class FakeTokens : ISecureTokenService
{
    private int _next;
    public GeneratedToken Generate()
    {
        var raw = ("tok" + Interlocked.Increment(ref _next).ToString("D4")).PadRight(43, 'x');
        return new GeneratedToken(raw, Hash(raw));
    }
    public byte[] Hash(string rawToken) => Encoding.UTF8.GetBytes("hash:" + rawToken);
}

public sealed class CapturingActionSender : IAccountActionMessageSender
{
    public readonly List<(Guid AccountId, AccountActionTokenPurpose Purpose, string Token)> Sent = new();
    public Task SendAsync(Guid accountId, string email, string displayName, AccountActionTokenPurpose purpose,
        string rawToken, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        Sent.Add((accountId, purpose, rawToken));
        return Task.CompletedTask;
    }
}

public sealed class InMemoryAccounts : IAccountLifecycleStore
{
    public readonly Dictionary<Guid, Account> Accounts = new();
    public readonly Dictionary<Guid, PasswordCredential> Credentials = new();
    public readonly Dictionary<Guid, AccountSecurityState> States = new();
    public readonly List<AccountActionToken> Tokens = new();
    public readonly List<OutboxMessage> Events = new();
    public readonly HashSet<Guid> ProvisionedAdmins = new();
    public readonly List<Guid> SessionRevocations = new();

    public Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) => work(cancellationToken);
    public Task<Account?> FindByEmailAsync(string email, CancellationToken ct)
        => Task.FromResult(Accounts.Values.FirstOrDefault(a => string.Equals(a.Email, email, StringComparison.OrdinalIgnoreCase)));
    public Task<Account?> FindAccountAsync(Guid accountId, CancellationToken ct) => Task.FromResult(Accounts.GetValueOrDefault(accountId));
    public Task<bool> WasProvisionedAsAssociationAdministratorAsync(Guid accountId, CancellationToken ct) => Task.FromResult(ProvisionedAdmins.Contains(accountId));
    public Task<Account?> LockAccountAsync(Guid accountId, CancellationToken ct) => FindAccountAsync(accountId, ct);
    public Task<PasswordCredential?> CredentialAsync(Guid accountId, CancellationToken ct) => Task.FromResult(Credentials.GetValueOrDefault(accountId));
    public Task<AccountSecurityState?> SecurityAsync(Guid accountId, CancellationToken ct) => Task.FromResult(States.GetValueOrDefault(accountId));
    public Task<AccountActionToken?> FindTokenAsync(byte[] hash, AccountActionTokenPurpose purpose, CancellationToken ct)
        => Task.FromResult(Tokens.FirstOrDefault(t => t.Purpose == purpose && t.TokenHash.SequenceEqual(hash)));
    public Task<bool> ConsumeAsync(byte[] hash, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct)
    {
        var token = Tokens.FirstOrDefault(t => t.Purpose == purpose && t.TokenHash.SequenceEqual(hash)
            && t.ConsumedAt == null && t.InvalidatedAt == null && t.ExpiresAt > now);
        if (token is null) return Task.FromResult(false);
        token.ConsumedAt = now;
        return Task.FromResult(true);
    }
    public Task InvalidateAsync(Guid accountId, AccountActionTokenPurpose purpose, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var t in Tokens.Where(t => t.AccountId == accountId && t.Purpose == purpose && t.ConsumedAt == null && t.InvalidatedAt == null))
            t.InvalidatedAt = now;
        return Task.CompletedTask;
    }
    public Task<bool> RecentlyIssuedAsync(Guid accountId, AccountActionTokenPurpose purpose, DateTimeOffset since, CancellationToken ct)
        => Task.FromResult(Tokens.Any(t => t.AccountId == accountId && t.Purpose == purpose && t.CreatedAt > since));
    public Task RevokeSessionsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        SessionRevocations.Add(accountId);
        return Task.CompletedTask;
    }
    public void AddRegistration(Account account, AccountSecurityState state, PasswordCredential credential)
    {
        Accounts[account.AccountId] = account;
        States[account.AccountId] = state;
        Credentials[account.AccountId] = credential;
    }
    public void AddToken(AccountActionToken token) => Tokens.Add(token);
    public void AddEvent(OutboxMessage message) => Events.Add(message);

    /// <summary>Seeds one account with password "Password1!" (hash from <see cref="FakePasswordHasher"/>).</summary>
    public Account Seed(string email = "owner@bizconnect.test", AccountStatus status = AccountStatus.ACTIVE, bool verified = true,
        string password = "Password1!", bool mustChange = false, AccountCreationSource source = AccountCreationSource.SELF_REGISTRATION,
        Guid? id = null)
    {
        var now = FixedClock.T0;
        var account = new Account
        {
            AccountId = id ?? Guid.NewGuid(), Email = email, DisplayName = "Nguyen Van A", Status = status,
            EmailVerifiedAt = verified ? now.AddDays(-10) : null, CreationSource = source,
            CreatedAt = now.AddDays(-10), UpdatedAt = now.AddDays(-10), StatusChangedAt = now.AddDays(-10)
        };
        AddRegistration(account,
            new AccountSecurityState { AccountId = account.AccountId, SecurityStamp = Guid.NewGuid(), UpdatedAt = now },
            new PasswordCredential { AccountId = account.AccountId, PasswordHash = "H:" + password, Algorithm = "fake",
                PasswordChangedAt = now.AddDays(-10), MustChangePassword = mustChange });
        return account;
    }
    public IEnumerable<string> EventTypes => Events.Select(e => e.EventType);
}

public sealed class InMemoryAuthentication : IAuthenticationStore
{
    public readonly Dictionary<Guid, Session> Sessions = new();
    public readonly Dictionary<Guid, Device> Devices = new();
    public readonly List<RefreshToken> Refresh = new();

    public Task<Device?> DeviceAsync(Guid accountId, byte[] hash, CancellationToken ct)
        => Task.FromResult(Devices.Values.FirstOrDefault(d => d.AccountId == accountId && d.DeviceIdentifierHash.SequenceEqual(hash)));
    public Task<Device?> DeviceAsync(Guid accountId, Guid deviceId, CancellationToken ct)
        => Task.FromResult(Devices.TryGetValue(deviceId, out var d) && d.AccountId == accountId ? d : null);
    public Task<Session?> SessionAsync(Guid accountId, Guid sessionId, CancellationToken ct)
        => Task.FromResult(Sessions.TryGetValue(sessionId, out var s) && s.AccountId == accountId ? s : null);
    public Task<Guid?> RefreshOwnerAsync(byte[] hash, CancellationToken ct)
    {
        var token = Refresh.FirstOrDefault(t => t.TokenHash.SequenceEqual(hash));
        return Task.FromResult(token is not null && Sessions.TryGetValue(token.SessionId, out var s) ? s.AccountId : (Guid?)null);
    }
    public Task<RefreshToken?> RefreshAsync(byte[] hash, CancellationToken ct) => Task.FromResult(Refresh.FirstOrDefault(t => t.TokenHash.SequenceEqual(hash)));
    public Task<bool> ConsumeAsync(Guid tokenId, DateTimeOffset now, CancellationToken ct)
    {
        var token = Refresh.FirstOrDefault(t => t.RefreshTokenId == tokenId && t.ConsumedAt == null && t.RevokedAt == null && t.ExpiresAt > now);
        if (token is null) return Task.FromResult(false);
        token.ConsumedAt = now;
        return Task.FromResult(true);
    }
    public Task RevokeAsync(Guid accountId, Guid? sessionId, Guid? deviceId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var s in Sessions.Values.Where(s => s.AccountId == accountId && (sessionId == null || s.SessionId == sessionId)
                     && (deviceId == null || s.DeviceId == deviceId)))
        {
            s.RevokedAt ??= now;
            foreach (var t in Refresh.Where(t => t.SessionId == s.SessionId)) t.RevokedAt ??= now;
        }
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<SessionView>> SessionsAsync(Guid accountId, Guid currentSession, CancellationToken ct, int page = 1, int pageSize = 20)
        => Task.FromResult<IReadOnlyList<SessionView>>(Sessions.Values.Where(s => s.AccountId == accountId && s.RevokedAt == null)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(s => new SessionView(s.SessionId, s.DeviceId, null, null, null, null, s.CreatedAt, s.LastSeenAt, s.IdleExpiresAt,
                s.AbsoluteExpiresAt, s.MfaVerifiedAt != null, s.RevokedAt, s.SessionId == currentSession)).ToList());
    public Task<IReadOnlyList<DeviceView>> DevicesAsync(Guid accountId, CancellationToken ct, int page = 1, int pageSize = 20)
        => Task.FromResult<IReadOnlyList<DeviceView>>(Devices.Values.Where(d => d.AccountId == accountId && d.RevokedAt == null)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(d => new DeviceView(d.DeviceId, d.DeviceName, d.Platform, d.Browser, d.FirstSeenAt, d.LastSeenAt, d.RevokedAt)).ToList());
    public void Add(Device device) => Devices[device.DeviceId] = device;
    public void Add(Session session) => Sessions[session.SessionId] = session;
    public void Add(RefreshToken token) => Refresh.Add(token);

    public Session OpenSession(Guid accountId, DateTimeOffset now, bool mfaVerified = false, Guid? deviceId = null)
    {
        var session = new Session { SessionId = Guid.NewGuid(), AccountId = accountId, DeviceId = deviceId, CreatedAt = now, LastSeenAt = now,
            IdleExpiresAt = now.AddMinutes(30), AbsoluteExpiresAt = now.AddDays(7), MfaVerifiedAt = mfaVerified ? now.AddMinutes(-1) : null };
        Add(session);
        return session;
    }
}

public sealed class FakeAccessTokens : IAccessTokenService
{
    public AccessTokenResult Issue(Guid accountId, Guid sessionId, Guid stamp, DateTimeOffset now, string? secondFactor = null)
        => new() { Token = $"jwt-{accountId:N}-{secondFactor ?? "pwd"}", ExpiresAt = now.AddMinutes(15) };
}

public sealed class NoopDummyVerifier : IDummyPasswordVerifier
{
    public int Calls;
    public void Verify(string password) => Calls++;
}

public sealed class FakeMfaRequirement : IMfaRequirementEvaluator
{
    public MfaDecision Decision { get; set; } = new(MfaRequirement.None, false);
    public Task<MfaDecision> EvaluateAsync(Guid accountId, DateTimeOffset now, CancellationToken ct) => Task.FromResult(Decision);
}

/// <summary>Challenges are "challenge:{purpose}"; Validate returns the configured identity only for the matching purpose.</summary>
public sealed class FakeChallenges : IMfaChallengeTokens
{
    public MfaChallengeIdentity? Identity { get; set; }
    public string? LastPurpose { get; private set; }
    public MfaChallengeResult Issue(Guid accountId, Guid sessionId, Guid stamp, string purpose, DateTimeOffset now)
    {
        LastPurpose = purpose;
        Identity = new MfaChallengeIdentity(accountId, sessionId, stamp, purpose);
        return new MfaChallengeResult { AuthenticationStatus = purpose, MfaChallengeToken = "challenge:" + purpose,
            ChallengeExpiresAt = now.AddMinutes(5), AvailableMethods = ["TOTP"] };
    }
    public MfaChallengeIdentity Validate(string token, string purpose)
    {
        if (Identity is null || token != "challenge:" + purpose || Identity.Purpose != purpose)
            throw new IamException("MFA_CHALLENGE_INVALID", ErrorKind.Unauthorized);
        return Identity;
    }
}

public sealed class PlainProtector : IMfaSecretProtector
{
    public ProtectedMfaSecret Encrypt(Guid factorId, Guid accountId, byte[] secret) => new(secret.ToArray(), "v1");
    public byte[] Decrypt(Guid factorId, Guid accountId, byte[] ciphertext, string keyVersion) => ciphertext.ToArray();
}

/// <summary>Code "123456" is valid at step T0, "654321" is the next window; anything else is wrong.</summary>
public sealed class FakeTotp : ITotpService
{
    public byte[] GenerateSecret() => Encoding.UTF8.GetBytes("secret-seed");
    public MfaSetupResult Setup(Guid factorId, string email, byte[] secret) => new()
    {
        FactorId = factorId, ManualKey = "MANUALKEY", OtpauthUri = $"otpauth://totp/BizConnect:{email}",
        Issuer = "BizConnect", AccountName = email, Digits = 6, Period = 30
    };
    public DateTimeOffset? Verify(byte[] secret, string code, DateTimeOffset now) => code switch
    {
        "123456" => now,
        "654321" => now.AddSeconds(30),
        _ => null
    };
}

public sealed class FakeRecoveryCodes : IRecoveryCodeService
{
    public IReadOnlyList<GeneratedToken> Generate()
        => Enumerable.Range(1, 8).Select(i => new GeneratedToken($"RC-{i:D4}", Encoding.UTF8.GetBytes($"rc:RC-{i:D4}"))).ToArray();
    public byte[]? Hash(string code) => string.IsNullOrWhiteSpace(code) ? null : Encoding.UTF8.GetBytes("rc:" + code);
}

public sealed class InMemoryMfa : IMfaStore
{
    public readonly List<MfaFactor> Factors = new();
    public readonly List<MfaRecoveryCode> Codes = new();
    private readonly HashSet<(Guid, DateTimeOffset)> _steps = new();
    public Task<MfaFactor?> ActiveAsync(Guid accountId, CancellationToken ct)
        => Task.FromResult(Factors.FirstOrDefault(f => f.AccountId == accountId && f.Status == MfaFactorStatus.ACTIVE));
    public Task<MfaFactor?> PendingAsync(Guid accountId, Guid factorId, CancellationToken ct)
        => Task.FromResult(Factors.FirstOrDefault(f => f.AccountId == accountId && f.FactorId == factorId && f.Status == MfaFactorStatus.PENDING));
    public Task RevokePendingAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var f in Factors.Where(f => f.AccountId == accountId && f.Status == MfaFactorStatus.PENDING)) { f.Status = MfaFactorStatus.REVOKED; f.RevokedAt = now; }
        return Task.CompletedTask;
    }
    public Task<bool> AcceptStepAsync(Guid factorId, MfaFactorStatus status, DateTimeOffset step, DateTimeOffset now, CancellationToken ct)
    {
        if (!_steps.Add((factorId, step))) return Task.FromResult(false);
        var factor = Factors.First(f => f.FactorId == factorId);
        if (factor.Status == MfaFactorStatus.PENDING) { factor.Status = MfaFactorStatus.ACTIVE; factor.VerifiedAt = now; }
        factor.LastUsedAt = now;
        return Task.FromResult(true);
    }
    public Task RevokeFactorAsync(Guid factorId, DateTimeOffset now, CancellationToken ct)
    {
        var factor = Factors.First(f => f.FactorId == factorId);
        factor.Status = MfaFactorStatus.REVOKED; factor.RevokedAt = now;
        return Task.CompletedTask;
    }
    public Task ExpireCodesAsync(Guid factorId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var c in Codes.Where(c => c.FactorId == factorId && c.UsedAt == null && c.ExpiresAt == null)) c.ExpiresAt = now;
        return Task.CompletedTask;
    }
    public Task<bool> ConsumeRecoveryAsync(Guid factorId, byte[] hash, DateTimeOffset now, CancellationToken ct)
    {
        var code = Codes.FirstOrDefault(c => c.FactorId == factorId && c.CodeHash.SequenceEqual(hash) && c.UsedAt == null && c.ExpiresAt == null);
        if (code is null) return Task.FromResult(false);
        code.UsedAt = now;
        return Task.FromResult(true);
    }
    public Task<int> RemainingAsync(Guid factorId, DateTimeOffset now, CancellationToken ct)
        => Task.FromResult(Codes.Count(c => c.FactorId == factorId && c.UsedAt == null && c.ExpiresAt == null));
    public Task<bool> PromoteAsync(Guid accountId, Guid sessionId, DateTimeOffset now, DateTimeOffset idle, DateTimeOffset absolute, CancellationToken ct)
        => Task.FromResult(true);
    public Task RevokeOtherSessionsAsync(Guid accountId, Guid keepSessionId, DateTimeOffset now, CancellationToken ct) => Task.CompletedTask;
    public void Add(MfaFactor factor) => Factors.Add(factor);
    public void Add(MfaRecoveryCode code) => Codes.Add(code);

    public MfaFactor SeedActive(Guid accountId, DateTimeOffset now)
    {
        var factor = new MfaFactor { FactorId = Guid.NewGuid(), AccountId = accountId, FactorType = MfaFactorType.TOTP,
            SecretCiphertext = Encoding.UTF8.GetBytes("secret-seed"), EncryptionKeyVersion = "v1", Status = MfaFactorStatus.ACTIVE,
            CreatedAt = now.AddDays(-1), VerifiedAt = now.AddDays(-1) };
        Factors.Add(factor);
        return factor;
    }
}

public sealed class FakeCurrent(Guid accountId, Guid sessionId, bool authenticated = true) : ICurrentAccount
{
    public bool IsAuthenticated { get; } = authenticated;
    public Guid AccountId { get; } = accountId;
    public Guid SessionId { get; } = sessionId;
}

/// <summary>Allows exactly the (permission, scope) pairs that a test grants; everything else is denied.</summary>
public sealed class FakeAuthorization : IScopedAuthorizationService
{
    private readonly HashSet<(string, ScopeType, Guid?)> _allowed = new();
    public bool AllowAll { get; set; }
    public string DenyReason { get; set; } = "PERMISSION_DENIED";
    public FakeAuthorization Allow(string permission, Scope scope) { _allowed.Add((permission, scope.Type, scope.Id)); return this; }
    public Task<AuthorizationDecision> AuthorizeAsync(Guid accountId, Guid sessionId, string permission, Scope scope, CancellationToken ct = default)
        => Task.FromResult(AllowAll || _allowed.Contains((permission, scope.Type, scope.Id))
            ? new AuthorizationDecision(true, "ALLOWED") : new AuthorizationDecision(false, DenyReason));
    public Task<EffectivePermissions> EffectiveAsync(Guid accountId, Guid sessionId, Scope scope, CancellationToken ct = default)
        => Task.FromResult(new EffectivePermissions(scope.Type, scope.Id, [],
            _allowed.Where(a => a.Item2 == scope.Type && a.Item3 == scope.Id).Select(a => a.Item1).ToList(), false));
}

public sealed class InMemoryAuthorizationStore : IAuthorizationStore
{
    public readonly Dictionary<Guid, Role> Roles = new();
    public readonly List<AccountRoleAssignment> Assignments = new();
    public readonly Dictionary<Guid, List<string>> RolePermissionCodes = new();
    public readonly List<PermissionView> Catalog = IamAuthorizationCatalog.Permissions
        .Select(p => new PermissionView(p.Code, p.Name, p.Description, "iam", p.CustomAssignable, p.Scopes, "ACTIVE")).ToList();
    public readonly List<(Guid Role, DateTimeOffset At)> Touched = new();

    public Task<T> TransactionAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct) => work(ct);
    public Task FlushAsync(CancellationToken ct) => Task.CompletedTask;
    public Task<AuthorizationSubject> SubjectAsync(Guid accountId, Guid sessionId, CancellationToken ct) => Task.FromResult(new AuthorizationSubject(true, null));
    public Task<IReadOnlyList<AuthorizationPath>> PathsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<AuthorizationPath>>(Assignments.Where(a => a.AccountId == accountId && Roles.ContainsKey(a.RoleId))
            .Select(a => new AuthorizationPath(a, Roles[a.RoleId],
                new Permission { Code = "iam.role_assignments.manage", Name = "x", ServiceName = "iam", Status = PermissionStatus.ACTIVE },
                [a.TargetScopeType])).ToList());
    public Task<IReadOnlyList<PermissionView>> PermissionsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<PermissionView>>(Catalog);
    public Task<Role?> RoleAsync(Guid id, CancellationToken ct) => Task.FromResult(Roles.GetValueOrDefault(id));
    public Task<Role?> SystemRoleAsync(string code, CancellationToken ct)
        => Task.FromResult(Roles.Values.FirstOrDefault(r => r.RoleType == RoleType.SYSTEM && r.Code == code));
    public Task<bool> RoleCodeExistsAsync(string code, OwnerScopeType type, Guid? id, CancellationToken ct)
        => Task.FromResult(Roles.Values.Any(r => r.Code == code && r.OwnerScopeType == type && r.OwnerScopeId == id));
    public Task<Page<RoleView>> RolesAsync(OwnerScopeType type, Guid? id, int page, int size, CancellationToken ct)
    {
        var items = Roles.Values.Where(r => r.OwnerScopeType == type && r.OwnerScopeId == id).Select(ScopeRules.View).ToList();
        return Task.FromResult(new Page<RoleView>(items.Skip((page - 1) * size).Take(size).ToList(), page, size, items.Count));
    }
    public Task<IReadOnlyList<PermissionView>> RolePermissionsAsync(Guid id, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<PermissionView>>(Catalog.Where(p => RolePermissionCodes.GetValueOrDefault(id)?.Contains(p.Code) == true).ToList());
    public Task ReplacePermissionsAsync(Role role, IReadOnlyList<string> codes, Guid actorId, DateTimeOffset now, CancellationToken ct)
    {
        RolePermissionCodes[role.RoleId] = codes.ToList();
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<ScopeType>> AssignedScopesAsync(Guid roleId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ScopeType>>(Assignments.Where(a => a.RoleId == roleId && a.Status == RoleAssignmentStatus.ACTIVE)
            .Select(a => a.TargetScopeType).Distinct().ToList());
    public Task<AccountRoleAssignment?> AssignmentAsync(Guid id, CancellationToken ct) => Task.FromResult(Assignments.FirstOrDefault(a => a.AssignmentId == id));
    public Task ExpireAssignmentsAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
    {
        foreach (var a in Assignments.Where(a => a.AccountId == accountId && a.Status == RoleAssignmentStatus.ACTIVE && a.ExpiresAt <= now))
            a.Status = RoleAssignmentStatus.EXPIRED;
        return Task.CompletedTask;
    }
    public Task<AccountRoleAssignment?> ActiveAssignmentAsync(Guid accountId, CancellationToken ct)
        => Task.FromResult(Assignments.FirstOrDefault(a => a.AccountId == accountId && a.Status == RoleAssignmentStatus.ACTIVE));
    public Task<Page<AssignmentView>> AssignmentsAsync(Scope scope, Guid? accountId, Guid? roleId, RoleAssignmentStatus? status, int page, int size,
        CancellationToken ct, bool latestPerAccount = false)
    {
        var items = Assignments.Where(a => a.TargetScopeType == scope.Type && a.TargetScopeId == scope.Id
                && (accountId == null || a.AccountId == accountId) && (roleId == null || a.RoleId == roleId) && (status == null || a.Status == status))
            .Select(ScopeRules.View).ToList();
        return Task.FromResult(new Page<AssignmentView>(items.Skip((page - 1) * size).Take(size).ToList(), page, size, items.Count));
    }
    public void Add(Role role) => Roles[role.RoleId] = role;
    public void Add(AccountRoleAssignment assignment) => Assignments.Add(assignment);
    public void Touch(Role role, DateTimeOffset now) => Touched.Add((role.RoleId, now));

    public Role SeedSystem(string code)
    {
        var role = new Role { RoleId = Guid.NewGuid(), Code = code, Name = code, RoleType = RoleType.SYSTEM,
            OwnerScopeType = OwnerScopeType.PLATFORM, Status = RoleStatus.ACTIVE, CreatedAt = FixedClock.T0 };
        Add(role);
        return role;
    }
    public Role SeedCustom(Guid tenantId, string code = "CONTENT_EDITOR", RoleStatus status = RoleStatus.ACTIVE, params string[] permissions)
    {
        var role = new Role { RoleId = Guid.NewGuid(), Code = code, Name = "Bien tap noi dung", RoleType = RoleType.CUSTOM,
            OwnerScopeType = OwnerScopeType.TENANT, OwnerScopeId = tenantId, Status = status, CreatedAt = FixedClock.T0 };
        Add(role);
        RolePermissionCodes[role.RoleId] = permissions.ToList();
        return role;
    }
    public AccountRoleAssignment Assign(Guid accountId, Role role, ScopeType type, Guid? scopeId,
        RoleAssignmentStatus status = RoleAssignmentStatus.ACTIVE)
    {
        var a = new AccountRoleAssignment { AssignmentId = Guid.NewGuid(), AccountId = accountId, RoleId = role.RoleId, TargetScopeType = type,
            TargetScopeId = scopeId, Status = status, GrantSourceType = RoleGrantSourceType.MANUAL, EffectiveFrom = FixedClock.T0.AddDays(-1),
            CreatedAt = FixedClock.T0.AddDays(-1), RevokedAt = status == RoleAssignmentStatus.REVOKED ? FixedClock.T0.AddHours(-1) : null };
        Add(a);
        return a;
    }
}

public sealed class FakeAdminStore(InMemoryAccounts accounts) : IAccountAdministrationStore
{
    public Task<Page<AdminAccountView>> ListAsync(string? search, AccountStatus? status, AccountCreationSource? source, bool? verified, int page, int size,
        DateTimeOffset now, CancellationToken ct)
    {
        var rows = accounts.Accounts.Values
            .Where(a => (search == null || a.Email.Contains(search)) && (status == null || a.Status == status)
                && (verified == null || (a.EmailVerifiedAt != null) == verified))
            .Select(View).ToList();
        return Task.FromResult(new Page<AdminAccountView>(rows.Skip((page - 1) * size).Take(size).ToList(), page, size, rows.Count));
    }
    public Task<AdminAccountDetail?> DetailAsync(Guid id, DateTimeOffset now, CancellationToken ct)
        => Task.FromResult(accounts.Accounts.TryGetValue(id, out var a) ? new AdminAccountDetail(View(a), 0, null, null, null, []) : null);
    public Task<int> ActiveSessionsAsync(Guid id, DateTimeOffset now, CancellationToken ct) => Task.FromResult(2);
    private static AdminAccountView View(Account a) => new(a.AccountId, a.Email, a.DisplayName, a.Phone, a.Status.ToString(), a.EmailVerifiedAt != null,
        a.CreationSource.ToString(), a.CreatedAt, a.UpdatedAt, a.Version, null, false, 0);
}

public sealed class FakeLastAdmin : ILastSuperAdminGuard
{
    public Guid? LastAdmin { get; set; }
    public Task<bool> HasUsableSuperAdminAsync(DateTimeOffset now, CancellationToken ct) => Task.FromResult(true);
    public Task<bool> HasAnySuperAdminAssignmentAsync(CancellationToken ct) => Task.FromResult(true);
    public Task EnsureCanDisableAsync(Guid accountId, DateTimeOffset now, CancellationToken ct)
        => accountId == LastAdmin ? throw new IamException("LAST_SUPER_ADMIN", ErrorKind.Conflict) : Task.CompletedTask;
}

public sealed class FakeStaffSender : IStaffWelcomeMessageSender
{
    public bool Accept { get; set; } = true;
    public string? LastPassword { get; private set; }
    public Task<bool> SendStaffWelcomeAsync(Guid requestId, Guid accountId, string email, string displayName, string roleName,
        string creatorDisplayName, string temporaryPassword, CancellationToken ct)
    {
        LastPassword = temporaryPassword;
        return Task.FromResult(Accept);
    }
}

public sealed class FakeOwnerLookup : ICompanyOwnerLookup
{
    public readonly Dictionary<Guid, List<CompanyOwnerAccount>> Owners = new();
    public Task<IReadOnlyList<CompanyOwnerRecipient>> LookupAsync(CompanyOwnerLookupInput input, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<CompanyOwnerRecipient>>([]);
    public Task<IReadOnlyList<CompanyOwnerAccount>> LookupCompanyAsync(Guid companyId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<CompanyOwnerAccount>>(Owners.GetValueOrDefault(companyId) ?? []);
}

/// <summary>Builds every IAM service against the in-memory fakes with production option defaults.</summary>
public sealed class IamHarness
{
    public readonly FixedClock Clock = new();
    public readonly InMemoryAccounts Accounts = new();
    public readonly InMemoryAuthentication Auth = new();
    public readonly InMemoryMfa Mfa = new();
    public readonly InMemoryAuthorizationStore Rbac = new();
    public readonly FakeAuthorization Authorization = new();
    public readonly FakePasswordHasher Hasher = new();
    public readonly FakeTokens Tokens = new();
    public readonly CapturingActionSender Sender = new();
    public readonly NoopDummyVerifier Dummy = new();
    public readonly FakeMfaRequirement Requirement = new();
    public readonly FakeChallenges Challenges = new();
    public readonly FakeStaffSender StaffSender = new();
    public readonly FakeLastAdmin LastAdmin = new();
    public readonly PasswordPolicy Policy = new(new PasswordPolicyOptions
    { MinimumLength = 8, MaximumLength = 128, RequireUppercase = true, RequireLowercase = true, RequireDigit = true, RequireNonAlphanumeric = true });
    public readonly PasswordPolicyOptions PasswordOptions = new() { MinimumLength = 8, MaximumLength = 128 };
    public readonly AccountActionTokenOptions TokenOptions = new();
    public readonly TotpOptions Totp = new();
    public readonly SessionOptions Sessions = new();

    public AccountLifecycleService Lifecycle() => new(Accounts, Hasher, Tokens, Sender, Policy, TokenOptions, Clock);
    public SessionTokenIssuer Issuer() => new(Auth, Tokens, new FakeAccessTokens(), new RefreshTokenOptions());
    public AuthenticationService Authentication() => new(Accounts, Auth, Hasher, Dummy, Tokens, Issuer(),
        new LoginSecurityPolicy(new LoginSecurityOptions()), Sessions, Requirement, Challenges, Totp, PasswordOptions, Clock);
    public InitialPasswordService InitialPassword() => new(Accounts, Auth, Challenges, Hasher, Policy, Lifecycle(), Clock);
    public MfaService MfaService() => new(Accounts, Auth, Mfa, Requirement, new PlainProtector(), new FakeTotp(), new FakeRecoveryCodes(),
        Challenges, Issuer(), Hasher, PasswordOptions, Totp, Sessions, Clock);
    public AccountAdministrationService Administration(ICurrentAccount current)
        => new(Rbac, new FakeAdminStore(Accounts), Accounts, Authorization, LastAdmin, current, Clock);
    public RoleManagementService Roles(ICurrentAccount current) => new(Rbac, Accounts, Authorization, current, new ScopeRules(), Clock);
    public BizConnect.IAM.Application.Features.Staff.StaffAccountService Staff(ICurrentAccount current)
        => new(Rbac, Accounts, new BizConnect.IAM.Application.Features.Staff.StaffDelegationValidator(Rbac, Authorization, new ScopeRules(), Clock),
            Authorization, current, StaffSender, Hasher, Policy, Clock);
    public SystemRoleAssignmentService SystemRoles() => new(Rbac, Accounts, Clock, LastAdmin);
}
