using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.RecoverBillingInbox;

namespace BizConnect.PlatformTenant.UnitTests.Features.BillingInbox.Commands;

// FN-012-03 Track and complete activation
public sealed class RecoverBillingInboxTests
{

    [Fact, UnitCase("FN-012-03", "UTCID04", "N", Pre = "Valid stored state", Input = "Recovery tick",
        Return = "One recovery call", Exception = "None")]
    public async Task FN012_03_UTCID04_RunsRecoveryOnce()
    {
        var transport = new FakeIntegrationTransport();

        await new RecoverBillingInboxCommandHandler(transport).Handle(new(), default);

        Assert.Equal(1, transport.Recoveries);
    }
}
