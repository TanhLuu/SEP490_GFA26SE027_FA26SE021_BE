using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Application.Features.Administration;
using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Authorization;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Application.Features.Staff;
using Xunit;

namespace BizConnect.IAM.UnitTests.Common;

/// <summary>The in-memory fakes and production option defaults every IAM handler is built from.</summary>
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
    public readonly ScopeRules Scopes = new();

    public AccountActions AccountActions() => new(Accounts, Hasher, Tokens, Sender, TokenOptions, Clock);
    public SessionActions SessionActions() => new(Accounts, Auth, Clock);
    public SessionTokenIssuer Issuer() => new(Auth, Tokens, new FakeAccessTokens(), new RefreshTokenOptions());
    public MfaActions MfaActions() => new(Accounts, Auth, Mfa, Requirement, new PlainProtector(), new FakeTotp(), new FakeRecoveryCodes(),
        Challenges, Issuer(), Hasher, PasswordOptions, Totp, Sessions, Clock);
    public AdminAccountActions AdminActions(ICurrentAccount current) => new(Accounts, Authorization, current);
    public RoleActions RoleActions(ICurrentAccount current) => new(Rbac, Accounts, Authorization, current, Scopes, Clock);
    public StaffActions StaffActions(ICurrentAccount current) => new(Accounts, Authorization, current, StaffSender);
    public StaffDelegationValidator Delegation() => new(Rbac, Authorization, Scopes, Clock);
}

public static class Expect
{
    public static async Task<IamException> Failure(Func<Task> action, string code)
    {
        var error = await Assert.ThrowsAsync<IamException>(action);
        Assert.Equal(code, error.Code);
        return error;
    }
}
