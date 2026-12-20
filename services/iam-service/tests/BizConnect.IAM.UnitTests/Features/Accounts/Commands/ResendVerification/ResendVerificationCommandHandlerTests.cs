using BizConnect.IAM.Application.Features.Accounts.Commands.RegisterAccount;
using BizConnect.IAM.Application.Features.Accounts.Commands.ResendVerification;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.ResendVerification;

/// <summary>
/// Only an eligible address outside the resend cooldown receives another verification code.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ResendVerificationCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task<RegisteredAccount> Register(string email = "new@bizconnect.test", string password = "Password1!", string? phone = "0912345678") =>
        new RegisterAccountCommandHandler(_h.Accounts, _h.Hasher, _h.Policy, _h.AccountActions(), _h.Clock)
            .Handle(new(new RegisterRequest { Email = email, Password = password, DisplayName = "Trần Thị B", Phone = phone }), default);

    private Task Resend(string email) => new ResendVerificationCommandHandler(_h.AccountActions()).Handle(new(new EmailRequest { Email = email }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task ResendIssuesNewCode()
    {
        await Register();
        _h.Clock.Now = FixedClock.T0.AddMinutes(2);

        await Resend("new@bizconnect.test");

        Assert.Equal(2, _h.Sender.Sent.Count);
        Assert.NotNull(_h.Accounts.Tokens[0].InvalidatedAt);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ResendTooSoonIsSilent()
    {
        await Register();
        _h.Clock.Now = FixedClock.T0.AddSeconds(30);

        await Resend("new@bizconnect.test");

        Assert.Single(_h.Sender.Sent);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task UnknownEmailIsSilent()
    {
        await Resend("missing@bizconnect.test");
        Assert.Empty(_h.Sender.Sent);
    }
}
