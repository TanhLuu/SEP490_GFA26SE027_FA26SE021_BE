using System.Reflection;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using Xunit;

namespace BizConnect.IAM.UnitTests;

public sealed class InitialPasswordTests
{
    private const string Initial = "Initial-Sample42!", Replacement = "Replacement-Sample42!";
    private sealed class Hasher : IPasswordHasher
    {
        public string Algorithm => "TEST_ONLY";
        public string HashPassword(string password) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(password)));
        public PasswordVerification Verify(string hash, string password) => hash == HashPassword(password) ? PasswordVerification.Success : PasswordVerification.Failed;
    }
    private sealed class Challenges(MfaChallengeIdentity identity) : IMfaChallengeTokens
    {
        public MfaChallengeIdentity Validate(string token, string purpose)
            => token == "valid" && purpose == "PASSWORD_CHANGE" ? identity : throw new IamException("MFA_CHALLENGE_INVALID", ErrorKind.Unauthorized);
        public MfaChallengeResult Issue(Guid a, Guid s, Guid stamp, string purpose, DateTimeOffset now)
            => new() { AuthenticationStatus = purpose == "PASSWORD_CHANGE" ? "PASSWORD_CHANGE_REQUIRED" : "MFA_REQUIRED",
                MfaChallengeToken = purpose, ChallengeExpiresAt = now.AddMinutes(5), AvailableMethods = new[] { purpose } };
    }
    // These ports are deliberately fail-closed: an unexpected dependency call fails the test.
    public class Port : DispatchProxy
    {
        public Func<MethodInfo, object?[], object?> InvokeMethod { get; set; } = (_, _) => throw new InvalidOperationException("Unexpected dependency call.");
        protected override object? Invoke(MethodInfo? method, object?[]? args) => InvokeMethod(method!, args!);
        public static T Create<T>(Func<MethodInfo, object?[], object?> callback) where T : class
        {
            var instance = DispatchProxy.Create<T, Port>();
            ((Port)(object)instance).InvokeMethod = callback;
            return instance;
        }
    }
    private sealed class Scenario
    {
        public DateTimeOffset Now { get; } = DateTimeOffset.UtcNow;
        public Account Account { get; } = new() { AccountId = Guid.NewGuid(), Email = "operator@example.test", DisplayName = "Operator", Status = AccountStatus.ACTIVE, EmailVerifiedAt = DateTimeOffset.UtcNow };
        public PasswordCredential Credential { get; }
        public AccountSecurityState State { get; }
        public Session Session { get; }
        public bool DeviceRevoked { get; set; }
        public bool IdentityWrong { get; set; }
        public int Revocations { get; private set; }
        public List<OutboxMessage> Events { get; } = new();
        public IAccountLifecycleStore Accounts { get; }
        public IAuthenticationStore Authentication { get; }
        public IPasswordHasher Passwords { get; } = new Hasher();
        public Scenario()
        {
            Credential = new() { AccountId = Account.AccountId, MustChangePassword = true, Algorithm = Passwords.Algorithm, PasswordHash = Passwords.HashPassword(Initial), CredentialVersion = 1 };
            State = new() { AccountId = Account.AccountId, SecurityStamp = Guid.NewGuid() };
            Session = new() { SessionId = Guid.NewGuid(), AccountId = Account.AccountId, CreatedAt = Now, IdleExpiresAt = Now.AddMinutes(5), AbsoluteExpiresAt = Now.AddMinutes(5) };
            Accounts = Port.Create<IAccountLifecycleStore>((m, a) => m.Name switch
            {
                "TransactionAsync" => ((Delegate)a[0]!).DynamicInvoke(a[1]),
                "LockAccountAsync" or "FindByEmailAsync" => Task.FromResult<Account?>(Account),
                "CredentialAsync" => Task.FromResult<PasswordCredential?>(Credential),
                "SecurityAsync" => Task.FromResult<AccountSecurityState?>(State),
                "InvalidateAsync" => Task.CompletedTask,
                "RevokeSessionsAsync" => Revoke(),
                "AddEvent" => AddEvent((OutboxMessage)a[0]!),
                _ => throw new InvalidOperationException("Unexpected account operation: " + m.Name)
            });
            Authentication = Port.Create<IAuthenticationStore>((m, a) => m.Name switch
            {
                "SessionAsync" => Task.FromResult<Session?>(Session),
                "DeviceAsync" => Task.FromResult<Device?>(new() { DeviceId = Session.DeviceId!.Value, DeviceIdentifierHash = new byte[32], AccountId = Account.AccountId, RevokedAt = DeviceRevoked ? Now : null }),
                "Add" when a[0] is Session => null,
                _ => throw new InvalidOperationException("Unexpected auth operation: " + m.Name)
            });
        }
        private Task Revoke() { Revocations++; Session.RevokedAt = Now; return Task.CompletedTask; }
        private object? AddEvent(OutboxMessage value) { Events.Add(value); return null; }
        private Challenges Tokens() => new(new(Account.AccountId, Session.SessionId, IdentityWrong ? Guid.NewGuid() : State.SecurityStamp, "PASSWORD_CHANGE"));
        public InitialPasswordService Service()
        {
            var policy = new PasswordPolicy(new());
            var lifecycle = new AccountLifecycleService(Accounts, Passwords, null!, null!, policy, new(), TimeProvider.System);
            return new(Accounts, Authentication, Tokens(), Passwords, policy, lifecycle, TimeProvider.System);
        }
        public AuthenticationService LoginService()
        {
            var mfa = Port.Create<IMfaRequirementEvaluator>((_, _) => Task.FromResult(new MfaDecision(MfaRequirement.EnrollmentRequired, true)));
            return new(Accounts, Authentication, Passwords, null!, null!, null!, new(new()), new(), mfa, Tokens(), new(), new(), TimeProvider.System);
        }
    }
    [Fact]
    public async Task Initial_password_is_required_before_MFA_and_no_access_or_refresh_token_is_issued()
    {
        var scenario = new Scenario();
        var result = await scenario.LoginService().LoginAsync(new() { Email = "operator@example.test", Password = Initial }, null);
        var challenge = Assert.IsType<MfaChallengeResult>(result);
        Assert.Equal("PASSWORD_CHANGE_REQUIRED", challenge.AuthenticationStatus);
        Assert.Equal("PASSWORD_CHANGE", challenge.MfaChallengeToken);
        Assert.Empty(scenario.Events);
    }
    [Fact]
    public async Task Successful_change_rotates_stamp_revokes_pending_session_hashes_password_and_rejects_replay()
    {
        var s = new Scenario(); var stamp = s.State.SecurityStamp;
        var service = s.Service();
        var request = new InitialPasswordRequest { ChallengeToken = "valid", NewPassword = Replacement };
        await service.CompleteAsync(request);
        Assert.False(s.Credential.MustChangePassword);
        Assert.Equal(2, s.Credential.CredentialVersion);
        Assert.NotEqual(stamp, s.State.SecurityStamp);
        Assert.Equal(PasswordVerification.Success, s.Passwords.Verify(s.Credential.PasswordHash, Replacement));
        Assert.Equal(PasswordVerification.Failed, s.Passwords.Verify(s.Credential.PasswordHash, Initial));
        Assert.Equal(1, s.Revocations);
        Assert.Equal("PasswordChanged", Assert.Single(s.Events).EventType);
        Assert.DoesNotContain(Replacement, JsonSerializer.Serialize(s.Events));
        var replay = await Assert.ThrowsAsync<IamException>(() => service.CompleteAsync(request));
        Assert.Equal("MFA_CHALLENGE_INVALID", replay.Code);
        Assert.Equal(1, s.Revocations);
    }
    [Theory]
    [InlineData("revoked")]
    [InlineData("expired")]
    [InlineData("stamp")]
    [InlineData("deactivated")]
    [InlineData("unverified")]
    [InlineData("completed")]
    [InlineData("mfa-verified")]
    [InlineData("device")]
    [InlineData("token")]
    public async Task Invalid_pending_identity_cannot_change_password(string mutation)
    {
        var s = new Scenario();
        switch (mutation)
        {
            case "revoked": s.Session.RevokedAt = s.Now; break;
            case "expired": s.Session.AbsoluteExpiresAt = s.Now; break;
            case "stamp": s.IdentityWrong = true; break;
            case "deactivated": s.Account.Status = AccountStatus.DEACTIVATED; break;
            case "unverified": s.Account.EmailVerifiedAt = null; break;
            case "completed": s.Credential.MustChangePassword = false; break;
            case "mfa-verified": s.Session.MfaVerifiedAt = s.Now; break;
            case "device": s.Session.DeviceId = Guid.NewGuid(); s.DeviceRevoked = true; break;
        }
        var before = s.Credential.PasswordHash;
        var error = await Assert.ThrowsAsync<IamException>(() => s.Service().CompleteAsync(new() { ChallengeToken = mutation == "token" ? "wrong" : "valid", NewPassword = Replacement }));
        Assert.Equal("MFA_CHALLENGE_INVALID", error.Code);
        Assert.Equal(before, s.Credential.PasswordHash);
        Assert.Equal(0, s.Revocations); Assert.Empty(s.Events);
    }
    [Theory]
    [InlineData("Initial-Sample42!", "PASSWORD_UNCHANGED")]
    [InlineData("weak", "PASSWORD_TOO_SHORT")]
    public async Task Invalid_new_password_preserves_pending_challenge_and_credential(string password, string code)
    {
        var s = new Scenario(); var before = s.Credential.PasswordHash;
        var error = await Assert.ThrowsAsync<IamException>(() => s.Service().CompleteAsync(new() { ChallengeToken = "valid", NewPassword = password }));
        Assert.Equal(code, error.Code);
        Assert.Equal(before, s.Credential.PasswordHash); Assert.True(s.Credential.MustChangePassword);
        Assert.Null(s.Session.RevokedAt); Assert.Empty(s.Events);
    }
}
