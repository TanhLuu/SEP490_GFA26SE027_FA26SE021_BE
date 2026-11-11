using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.RecoverBillingInbox;

namespace BizConnect.PlatformTenant.UnitTests.Features.BillingInbox.Commands;

// FN-012-03 Track and complete activation
public sealed class RecoverBillingInboxTests
{

    [Fact, UnitCase("FN-012-03", "UTCID03", "N", Pre = "Billing inbox has messages waiting for recovery", Input = "Recovery tick",
        Return = "One recovery call", Exception = "None")]
    public async Task FN012_03_UTCID03_RunsRecoveryOnce()
    {
        var transport = new FakeIntegrationTransport();

        await new RecoverBillingInboxCommandHandler(transport).Handle(new(), default);

        Assert.Equal(1, transport.Recoveries);
    }
}
