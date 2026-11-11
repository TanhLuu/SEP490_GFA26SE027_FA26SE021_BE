using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents.Commands.PublishIamEvents;

namespace BizConnect.PlatformTenant.UnitTests.Features.IntegrationEvents.Commands;

// FN-012-03 Track and complete activation
public sealed class PublishIamEventsTests
{

    [Fact, UnitCase("FN-012-03", "UTCID08", "N", Pre = "IAM integration events pending in the outbox", Input = "Outbox tick",
        Return = "Attempted/published/failed counts forwarded", Exception = "None")]
    public async Task FN012_03_UTCID08_ReturnsDispatcherOutcome()
    {
        var transport = new FakeIntegrationTransport();

        var result = await new PublishIamEventsCommandHandler(transport).Handle(new(), default);

        Assert.Equal(transport.DispatchResult, result);
        Assert.Equal(1, transport.Dispatches);
    }
}
