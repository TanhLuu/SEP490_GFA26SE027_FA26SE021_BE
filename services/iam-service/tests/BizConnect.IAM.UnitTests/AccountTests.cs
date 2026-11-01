using BizConnect.IAM.Application.Common;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Enums;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.IAM.UnitTests;

/// <summary>FN-001 registration/verification, FN-003 password recovery/change, FN-005 personal profile.</summary>
public sealed partial class AccountTests
{
    private readonly IamHarness _h = new();
    private static RegisterRequest Register(string email = "new@bizconnect.test", string password = "Password1!", string name = "Tran Thi B", string? phone = "0912345678")
        => new() { Email = email, Password = password, DisplayName = name, Phone = phone };

    // FN-001-01 Account registration
    [Fact, UnitCase("FN-001-01", "UTCID01", "N", Pre = "Email not registered yet", Input = "email=new@bizconnect.test; password=Password1!; phone=0912345678",
        Return = "Account PENDING_VERIFICATION; verification token sent by email", Log = "AccountRegistered")]
    public async Task FN001_01_UTCID01_Register_NewEmail_CreatesPendingAccount()
    {
        var result = await _h.Lifecycle().RegisterAsync(Register());
        Assert.Equal("PENDING_VERIFICATION", result.Status);
        Assert.Equal("BUSINESS_OWNER", result.OnboardingRole);
        Assert.Single(_h.Sender.Sent, s => s.Purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION);
        Assert.Contains("AccountRegistered", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-001-01", "UTCID02", "A", Pre = "Email owner@bizconnect.test already registered", Input = "email=OWNER@bizconnect.test",
        Return = "No account created", Exception = "IamException EMAIL_ALREADY_REGISTERED")]
    public async Task FN001_01_UTCID02_Register_ExistingEmail_Conflict()
    {
        _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().RegisterAsync(Register("OWNER@bizconnect.test")));
        Assert.Equal("EMAIL_ALREADY_REGISTERED", ex.Code);
        Assert.Single(_h.Accounts.Accounts);
    }

    [Fact, UnitCase("FN-001-01", "UTCID03", "A", Pre = "Email not registered yet", Input = "password=password1! (no uppercase)",
        Return = "No account created", Exception = "IamException PASSWORD_REQUIRES_UPPERCASE")]
    public async Task FN001_01_UTCID03_Register_WeakPassword_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().RegisterAsync(Register(password: "password1!")));
        Assert.Equal("PASSWORD_REQUIRES_UPPERCASE", ex.Code);
        Assert.Empty(_h.Accounts.Accounts);
    }

    [Fact, UnitCase("FN-001-01", "UTCID04", "B", Pre = "Email not registered yet", Input = "password=Pass1!aa (8 chars, minimum length)",
        Return = "Account created", Log = "AccountRegistered")]
    public async Task FN001_01_UTCID04_Register_MinimumLengthPassword_Accepted()
    {
        var result = await _h.Lifecycle().RegisterAsync(Register(password: "Pass1!aa"));
        Assert.Equal("PENDING_VERIFICATION", result.Status);
    }

    [Fact, UnitCase("FN-001-01", "UTCID05", "A", Pre = "Email not registered yet", Input = "phone=091234567 (9 digits)",
        Return = "No account created", Exception = "IamException INVALID_PHONE")]
    public async Task FN001_01_UTCID05_Register_InvalidPhone_Rejected()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().RegisterAsync(Register(phone: "091234567")));
        Assert.Equal("INVALID_PHONE", ex.Code);
    }

    // FN-001-02 Verify email and resend code
    [Fact, UnitCase("FN-001-02", "UTCID01", "N", Pre = "Account PENDING_VERIFICATION with valid verification token", Input = "token from registration email",
        Return = "Account ACTIVE; EmailVerifiedAt = T0", Log = "AccountEmailVerified")]
    public async Task FN001_02_UTCID01_VerifyEmail_ValidToken_ActivatesAccount()
    {
        var service = _h.Lifecycle();
        var registered = await service.RegisterAsync(Register());
        await service.VerifyEmailAsync(_h.Sender.Sent[0].Token);
        var account = _h.Accounts.Accounts[registered.AccountId];
        Assert.Equal(AccountStatus.ACTIVE, account.Status);
        Assert.Equal(FixedClock.T0, account.EmailVerifiedAt);
        Assert.Contains("AccountEmailVerified", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-001-02", "UTCID02", "A", Pre = "Token already used once", Input = "same token a second time",
        Return = "Status unchanged", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID02_VerifyEmail_ReusedToken_Rejected()
    {
        var service = _h.Lifecycle();
        await service.RegisterAsync(Register());
        var token = _h.Sender.Sent[0].Token;
        await service.VerifyEmailAsync(token);
        var ex = await Assert.ThrowsAsync<IamException>(() => service.VerifyEmailAsync(token));
        Assert.Equal("INVALID_ACTION_TOKEN", ex.Code);
    }

    [Fact, UnitCase("FN-001-02", "UTCID03", "B", Pre = "Token issued 24 hours ago (lifetime 24h)", Input = "token at exactly its expiry time",
        Return = "Account stays PENDING_VERIFICATION", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN001_02_UTCID03_VerifyEmail_AtExpiry_Rejected()
    {
        var service = _h.Lifecycle();
        var registered = await service.RegisterAsync(Register());
        _h.Clock.Now = FixedClock.T0.AddHours(24);
        var ex = await Assert.ThrowsAsync<IamException>(() => service.VerifyEmailAsync(_h.Sender.Sent[0].Token));
        Assert.Equal("INVALID_ACTION_TOKEN", ex.Code);
        Assert.Equal(AccountStatus.PENDING_VERIFICATION, _h.Accounts.Accounts[registered.AccountId].Status);
    }

    [Fact, UnitCase("FN-001-02", "UTCID04", "N", Pre = "Account PENDING_VERIFICATION, last token issued 2 minutes ago", Input = "resend for the account email",
        Return = "Old token invalidated, new token sent")]
    public async Task FN001_02_UTCID04_Resend_AfterCooldown_IssuesNewToken()
    {
        var service = _h.Lifecycle();
        await service.RegisterAsync(Register());
        _h.Clock.Now = FixedClock.T0.AddMinutes(2);
        await service.ResendVerificationAsync("new@bizconnect.test");
        Assert.Equal(2, _h.Sender.Sent.Count);
        Assert.NotNull(_h.Accounts.Tokens[0].InvalidatedAt);
    }

    [Fact, UnitCase("FN-001-02", "UTCID05", "A", Pre = "Token issued 30 seconds ago (cooldown 1 minute)", Input = "resend for the account email",
        Return = "No new token, no error (anti-enumeration)")]
    public async Task FN001_02_UTCID05_Resend_WithinCooldown_IsSilent()
    {
        var service = _h.Lifecycle();
        await service.RegisterAsync(Register());
        _h.Clock.Now = FixedClock.T0.AddSeconds(30);
        await service.ResendVerificationAsync("new@bizconnect.test");
        Assert.Single(_h.Sender.Sent);
    }

    // FN-003-01 Request and complete password recovery
    [Fact, UnitCase("FN-003-01", "UTCID01", "N", Pre = "ACTIVE verified account", Input = "forgot password email=owner@bizconnect.test",
        Return = "Reset token emailed", Log = "PasswordResetRequested")]
    public async Task FN003_01_UTCID01_ForgotPassword_ActiveAccount_SendsToken()
    {
        _h.Accounts.Seed();
        await _h.Lifecycle().ForgotPasswordAsync("owner@bizconnect.test");
        Assert.Single(_h.Sender.Sent, s => s.Purpose == AccountActionTokenPurpose.PASSWORD_RESET);
        Assert.Contains("PasswordResetRequested", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-003-01", "UTCID02", "A", Pre = "No account with this email", Input = "email=unknown@bizconnect.test",
        Return = "Nothing sent; same response (no account enumeration)")]
    public async Task FN003_01_UTCID02_ForgotPassword_UnknownEmail_IsSilent()
    {
        await _h.Lifecycle().ForgotPasswordAsync("unknown@bizconnect.test");
        Assert.Empty(_h.Sender.Sent);
    }

    [Fact, UnitCase("FN-003-01", "UTCID03", "N", Pre = "Reset token issued", Input = "token; newPassword=NewPass2@",
        Return = "Password replaced; all sessions revoked; security stamp rotated", Log = "PasswordResetCompleted")]
    public async Task FN003_01_UTCID03_ResetPassword_ValidToken_ReplacesPassword()
    {
        var account = _h.Accounts.Seed();
        var stamp = _h.Accounts.States[account.AccountId].SecurityStamp;
        var service = _h.Lifecycle();
        await service.ForgotPasswordAsync(account.Email);
        await service.ResetPasswordAsync(new ResetPasswordRequest { Token = _h.Sender.Sent[0].Token, NewPassword = "NewPass2@" });
        Assert.Equal("H:NewPass2@", _h.Accounts.Credentials[account.AccountId].PasswordHash);
        Assert.NotEqual(stamp, _h.Accounts.States[account.AccountId].SecurityStamp);
        Assert.Contains(account.AccountId, _h.Accounts.SessionRevocations);
    }

    [Fact, UnitCase("FN-003-01", "UTCID04", "B", Pre = "Reset token issued 30 minutes ago (lifetime 30 min)", Input = "token at expiry; newPassword=NewPass2@",
        Return = "Password unchanged", Exception = "IamException INVALID_ACTION_TOKEN")]
    public async Task FN003_01_UTCID04_ResetPassword_AtExpiry_Rejected()
    {
        var account = _h.Accounts.Seed();
        var service = _h.Lifecycle();
        await service.ForgotPasswordAsync(account.Email);
        _h.Clock.Now = FixedClock.T0.AddMinutes(30);
        var ex = await Assert.ThrowsAsync<IamException>(() =>
            service.ResetPasswordAsync(new ResetPasswordRequest { Token = _h.Sender.Sent[0].Token, NewPassword = "NewPass2@" }));
        Assert.Equal("INVALID_ACTION_TOKEN", ex.Code);
        Assert.Equal("H:Password1!", _h.Accounts.Credentials[account.AccountId].PasswordHash);
    }

    [Fact, UnitCase("FN-003-01", "UTCID05", "A", Pre = "SUSPENDED account", Input = "forgot password for that email",
        Return = "No token sent")]
    public async Task FN003_01_UTCID05_ForgotPassword_SuspendedAccount_NoToken()
    {
        _h.Accounts.Seed(status: AccountStatus.SUSPENDED);
        await _h.Lifecycle().ForgotPasswordAsync("owner@bizconnect.test");
        Assert.Empty(_h.Sender.Sent);
    }

    // FN-003-02 Change password while signed in
    [Fact, UnitCase("FN-003-02", "UTCID01", "N", Pre = "Signed-in ACTIVE account, password Password1!", Input = "current=Password1!; new=NewPass2@",
        Return = "Password changed; other sessions revoked", Log = "PasswordChanged")]
    public async Task FN003_02_UTCID01_ChangePassword_Valid_Changes()
    {
        var account = _h.Accounts.Seed();
        await _h.Lifecycle().ChangePasswordAsync(account.AccountId, new ChangePasswordRequest { CurrentPassword = "Password1!", NewPassword = "NewPass2@" });
        Assert.Equal("H:NewPass2@", _h.Accounts.Credentials[account.AccountId].PasswordHash);
        Assert.Equal(2, _h.Accounts.Credentials[account.AccountId].CredentialVersion);
        Assert.Contains("PasswordChanged", _h.Accounts.EventTypes);
    }

    [Fact, UnitCase("FN-003-02", "UTCID02", "A", Pre = "Signed-in ACTIVE account", Input = "current=Wrong1!x; new=NewPass2@",
        Return = "Password unchanged", Exception = "IamException CURRENT_PASSWORD_INVALID")]
    public async Task FN003_02_UTCID02_ChangePassword_WrongCurrent_Rejected()
    {
        var account = _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().ChangePasswordAsync(account.AccountId,
            new ChangePasswordRequest { CurrentPassword = "Wrong1!x", NewPassword = "NewPass2@" }));
        Assert.Equal("CURRENT_PASSWORD_INVALID", ex.Code);
    }

    [Fact, UnitCase("FN-003-02", "UTCID03", "A", Pre = "Signed-in ACTIVE account", Input = "current=Password1!; new=Password1! (same)",
        Return = "Password unchanged", Exception = "IamException PASSWORD_UNCHANGED")]
    public async Task FN003_02_UTCID03_ChangePassword_SamePassword_Rejected()
    {
        var account = _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().ChangePasswordAsync(account.AccountId,
            new ChangePasswordRequest { CurrentPassword = "Password1!", NewPassword = "Password1!" }));
        Assert.Equal("PASSWORD_UNCHANGED", ex.Code);
    }

    [Fact, UnitCase("FN-003-02", "UTCID04", "B", Pre = "Signed-in ACTIVE account", Input = "new password of 129 characters (max 128)",
        Return = "Password unchanged", Exception = "IamException PASSWORD_TOO_LONG")]
    public async Task FN003_02_UTCID04_ChangePassword_TooLong_Rejected()
    {
        var account = _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().ChangePasswordAsync(account.AccountId,
            new ChangePasswordRequest { CurrentPassword = "Password1!", NewPassword = "Aa1!" + new string('x', 125) }));
        Assert.Equal("PASSWORD_TOO_LONG", ex.Code);
    }

    // FN-005-01 View personal profile
    [Fact, UnitCase("FN-005-01", "UTCID01", "N", Pre = "Self-registered ACTIVE account", Input = "accountId of the signed-in user",
        Return = "Profile with email, status ACTIVE, onboardingRole BUSINESS_OWNER")]
    public async Task FN005_01_UTCID01_GetProfile_SelfRegistered_ReturnsBusinessOwnerRole()
    {
        var account = _h.Accounts.Seed();
        var profile = await _h.Lifecycle().GetMyProfileAsync(account.AccountId);
        Assert.Equal(account.Email, profile.Email);
        Assert.Equal("ACTIVE", profile.Status);
        Assert.Equal("BUSINESS_OWNER", profile.OnboardingRole);
    }

    [Fact, UnitCase("FN-005-01", "UTCID02", "N", Pre = "Invited account provisioned as association administrator", Input = "accountId",
        Return = "onboardingRole ASSOCIATION_ADMIN")]
    public async Task FN005_01_UTCID02_GetProfile_ProvisionedAdmin_ReturnsAssociationAdminRole()
    {
        var account = _h.Accounts.Seed(source: AccountCreationSource.INVITATION);
        _h.Accounts.ProvisionedAdmins.Add(account.AccountId);
        Assert.Equal("ASSOCIATION_ADMIN", (await _h.Lifecycle().GetMyProfileAsync(account.AccountId)).OnboardingRole);
    }

    [Fact, UnitCase("FN-005-01", "UTCID03", "A", Pre = "No account", Input = "random accountId",
        Return = "No profile", Exception = "IamException ACCOUNT_NOT_FOUND")]
    public async Task FN005_01_UTCID03_GetProfile_Unknown_NotFound()
    {
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().GetMyProfileAsync(Guid.NewGuid()));
        Assert.Equal("ACCOUNT_NOT_FOUND", ex.Code);
    }

    // FN-005-02 Update personal profile
    [Fact, UnitCase("FN-005-02", "UTCID01", "N", Pre = "ACTIVE account", Input = "displayName=' Le Van C '; phone=0987654321",
        Return = "Name trimmed to 'Le Van C', phone saved")]
    public async Task FN005_02_UTCID01_UpdateProfile_Valid_Saves()
    {
        var account = _h.Accounts.Seed();
        var profile = await _h.Lifecycle().UpdateMyProfileAsync(account.AccountId, new UpdateProfileRequest { DisplayName = " Le Van C ", Phone = "0987654321" });
        Assert.Equal("Le Van C", profile.DisplayName);
        Assert.Equal("0987654321", profile.Phone);
    }

    [Fact, UnitCase("FN-005-02", "UTCID02", "A", Pre = "SUSPENDED account", Input = "displayName=Le Van C",
        Return = "Profile unchanged", Exception = "IamException ACCOUNT_NOT_ELIGIBLE")]
    public async Task FN005_02_UTCID02_UpdateProfile_Suspended_Rejected()
    {
        var account = _h.Accounts.Seed(status: AccountStatus.SUSPENDED);
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().UpdateMyProfileAsync(account.AccountId, new UpdateProfileRequest { DisplayName = "Le Van C" }));
        Assert.Equal("ACCOUNT_NOT_ELIGIBLE", ex.Code);
    }

    [Fact, UnitCase("FN-005-02", "UTCID03", "B", Pre = "ACTIVE account", Input = "displayName of 151 characters (max 150)",
        Return = "Profile unchanged", Exception = "IamException INVALID_DISPLAY_NAME")]
    public async Task FN005_02_UTCID03_UpdateProfile_NameTooLong_Rejected()
    {
        var account = _h.Accounts.Seed();
        var ex = await Assert.ThrowsAsync<IamException>(() => _h.Lifecycle().UpdateMyProfileAsync(account.AccountId, new UpdateProfileRequest { DisplayName = new string('a', 151) }));
        Assert.Equal("INVALID_DISPLAY_NAME", ex.Code);
    }

    [Fact, UnitCase("FN-005-02", "UTCID04", "B", Pre = "ACTIVE account", Input = "displayName of exactly 150 characters; phone empty",
        Return = "Saved; phone null")]
    public async Task FN005_02_UTCID04_UpdateProfile_NameAtLimit_Saved()
    {
        var account = _h.Accounts.Seed();
        var profile = await _h.Lifecycle().UpdateMyProfileAsync(account.AccountId, new UpdateProfileRequest { DisplayName = new string('a', 150), Phone = " " });
        Assert.Equal(150, profile.DisplayName.Length);
        Assert.Null(profile.Phone);
    }
}
