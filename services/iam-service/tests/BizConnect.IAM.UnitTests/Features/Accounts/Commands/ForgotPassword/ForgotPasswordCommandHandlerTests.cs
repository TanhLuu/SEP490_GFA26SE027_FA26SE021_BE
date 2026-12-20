using BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.ForgotPassword;

/// <summary>
/// Unknown and invalid addresses complete silently to avoid exposing registered accounts. Only an eligible
/// account receives a reset code.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ForgotPasswordCommandHandlerTests
{
    private readonly IamHarness _h = new();

    private Task Forgot(string email) => new ForgotPasswordCommandHandler(_h.AccountActions()).Handle(new(new EmailRequest { Email = email }), default);

    [Fact]
    public async Task UnknownEmailIsSilent()
    {
        await Forgot("unknown@bizconnect.test");

        Assert.Empty(_h.Sender.Sent);
    }

    [Fact]
    public async Task ActiveAccountSendsResetToken()
    {
        var account = _h.Accounts.Seed();
        await Forgot(account.Email);
        var delivery = Assert.Single(_h.Sender.Sent);
        Assert.Equal(account.AccountId, delivery.AccountId);
        Assert.Equal(BizConnect.IAM.Domain.Enums.AccountActionTokenPurpose.PASSWORD_RESET, delivery.Purpose);
        Assert.Single(_h.Accounts.Tokens);
    }

    [Fact]
    public async Task EmptyEmailCompletesWithoutIssuingResetCode()
    {
        await Forgot("");

        Assert.Empty(_h.Accounts.Tokens);
        Assert.Empty(_h.Sender.Sent);
    }
}
