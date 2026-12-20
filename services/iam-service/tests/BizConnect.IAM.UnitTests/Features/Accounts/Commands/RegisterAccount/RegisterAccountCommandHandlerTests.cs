using BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.RegisterAccount;

/// <summary>
/// Registration starts pending email verification. Email uniqueness ignores case and the phone number is
/// optional.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RegisterAccountCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task<RegisteredAccount> Register(string email = "new@bizconnect.test", string password = "Password1!", string? phone = "0912345678") =>
        new RegisterAccountCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new RegisterRequest { Email = email, Password = password, DisplayName = "Trần Thị B", Phone = phone }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RegistersPendingAccount()
    {
        var result = await Register();

        Assert.Equal("PENDING_VERIFICATION", result.Status);
        var sent = Assert.Single(_h.Sender.Sent, s => s.Purpose == AccountActionTokenPurpose.EMAIL_VERIFICATION);
        Assert.Matches("^[0-9]{6}$", sent.Token);
        Assert.Contains("AccountRegistered", _h.Accounts.EventTypes);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task EmailIsUniqueIgnoringCase()
    {
        _h.Accounts.Seed();

        await Expect.Failure(() => Register("OWNER@bizconnect.test"), "EMAIL_ALREADY_REGISTERED");
        Assert.Single(_h.Accounts.Accounts);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task NullPhoneBoundaryStillRegistersAccount()
    {
        var result = await Register(phone: null);
        Assert.Equal("PENDING_VERIFICATION", result.Status);
    }
}
