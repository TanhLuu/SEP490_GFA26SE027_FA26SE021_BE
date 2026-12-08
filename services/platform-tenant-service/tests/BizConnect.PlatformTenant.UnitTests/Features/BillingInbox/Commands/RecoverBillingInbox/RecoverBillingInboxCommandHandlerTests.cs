using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.RecoverBillingInbox;

namespace BizConnect.PlatformTenant.UnitTests.Features.BillingInbox.Commands.RecoverBillingInbox;

public sealed class RecoverBillingInboxCommandHandlerTests
{

    [Fact]
    public async Task RunsRecoveryOnce()
    {
        var transport = new FakeIntegrationTransport();

        await new RecoverBillingInboxCommandHandler(transport).Handle(new(), default);

        Assert.Equal(1, transport.Recoveries);
    }

    [Fact]
    public async Task RepeatedRecoveryIncrementsCounterBoundary()
    {
        var transport = new FakeIntegrationTransport();
        await new RecoverBillingInboxCommandHandler(transport).Handle(new(), default);
        await new RecoverBillingInboxCommandHandler(transport).Handle(new(), default);
        Assert.Equal(2, transport.Recoveries);
    }

    [Fact]
    public async Task NullTransportThrows()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => new RecoverBillingInboxCommandHandler(null!).Handle(new(), default));
    }
}
