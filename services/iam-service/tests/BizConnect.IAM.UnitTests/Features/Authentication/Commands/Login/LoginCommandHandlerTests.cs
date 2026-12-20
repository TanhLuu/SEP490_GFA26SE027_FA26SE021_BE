using BizConnect.IAM.Application.Features.Authentication;
using BizConnect.IAM.Application.Features.Mfa;
using BizConnect.IAM.Domain.Entities;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;
using static BizConnect.IAM.UnitTests.Common.AuthFlow;

namespace BizConnect.IAM.UnitTests.Features.Authentication.Commands.Login;

/// <summary>
/// Check lockout, verification and channel restrictions before issuing a session. Existing passwords remain
/// valid after policy changes.
/// </summary>
[Trait("Scope", "Core")]
public sealed class LoginCommandHandlerTests
{
    private readonly IamHarness _h = new();

    [Fact]
    public async Task SignsIn()
    {
        _h.Accounts.Seed();

        var pair = Assert.IsType<TokenPair>(await _h.Login(Credentials()));

        Assert.StartsWith("jwt-", pair.AccessToken);
        Assert.Single(_h.Auth.Sessions);
    }

    [Fact]
    public async Task APasswordLongerThanTheCurrentLimitStillSignsIn()
    {
        var password = "Aa1!" + new string('x', 32); // set before passwords were limited to 16 characters
        _h.Accounts.Seed(password: password);

        Assert.IsType<TokenPair>(await _h.Login(Credentials(password: password)));
    }

    [Fact]
    public async Task RevokedDeviceSignsInAgainWithPassword()
    {
        var account = _h.Accounts.Seed();
        var device = new Device { DeviceId = Guid.NewGuid(), AccountId = account.AccountId,
            DeviceIdentifierHash = _h.Tokens.Hash("browser-1"), FirstSeenAt = FixedClock.T0.AddDays(-1), RevokedAt = FixedClock.T0.AddHours(-1) };
        _h.Auth.Add(device);

        Assert.IsType<TokenPair>(await _h.Login(Credentials(device: new LoginDevice { Identifier = "browser-1" })));

        Assert.Null(device.RevokedAt);
        Assert.Equal(device.DeviceId, Assert.Single(_h.Auth.Sessions).Value.DeviceId);
    }

    [Fact]
    public async Task FifthFailureLocks()
    {
        var account = _h.Accounts.Seed();
        _h.Accounts.States[account.AccountId].FailedLoginCount = 4;

        await Expect.Failure(() => _h.Login(Credentials(password: "Wrong1!x")), "INVALID_CREDENTIALS");
        Assert.Empty(_h.Auth.Sessions);
        Assert.Equal(FixedClock.T0.AddMinutes(15), _h.Accounts.States[account.AccountId].LockedUntil);
    }

    [Fact]
    public Task LockedAccountIsRefused()
    {
        _h.Accounts.States[_h.Accounts.Seed().AccountId].LockedUntil = FixedClock.T0.AddMinutes(10);
        return Expect.Failure(() => _h.Login(Credentials()), "ACCOUNT_TEMPORARILY_LOCKED");
    }

    [Fact]
    public Task SuspendedAccountIsRefused()
    {
        _h.Accounts.Seed(status: AccountStatus.SUSPENDED);
        return Expect.Failure(() => _h.Login(Credentials()), "ACCOUNT_SUSPENDED");
    }

    [Fact]
    public Task UnverifiedAccountIsRefused()
    {
        _h.Accounts.Seed(status: AccountStatus.PENDING_VERIFICATION, verified: false);
        return Expect.Failure(() => _h.Login(Credentials()), "EMAIL_VERIFICATION_REQUIRED");
    }


    [Fact]
    public async Task AdministratorCannotStartBusinessMobileSession()
    {
        var account = _h.Accounts.Seed();
        _h.Requirement.Administrator = true;
        var request = new LoginRequest
        {
            Email = account.Email,
            Password = "Password1!",
            Channel = "BUSINESS_MOBILE",
            Device = new LoginDevice { Identifier = "mobile-1" }
        };

        await Expect.Failure(() => _h.Login(request), "WEB_ONLY_ACCOUNT");

        // Rejection must precede device registration, MFA and session creation.
        Assert.Empty(_h.Auth.Devices);
        Assert.Null(_h.Challenges.LastPurpose);
        Assert.Empty(_h.Auth.Sessions);
    }
}
