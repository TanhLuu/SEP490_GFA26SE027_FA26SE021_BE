using BizConnect.IAM.Application.Features.Accounts.Commands.ForgotPassword;
using BizConnect.IAM.Application.Features.Accounts;
using BizConnect.IAM.UnitTests.Common;
using Xunit;

namespace BizConnect.IAM.UnitTests.Features.Accounts.Commands.ForgotPassword;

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
        Assert.Single(_h.Sender.Sent);
    }

    [Fact]
    public async Task EmptyEmailIsRejectedOrSilent()
    {
        try
        {
            await Forgot("");
            Assert.Empty(_h.Sender.Sent);
        }
        catch (Exception)
        {
            Assert.Empty(_h.Sender.Sent);
        }
    }
}
