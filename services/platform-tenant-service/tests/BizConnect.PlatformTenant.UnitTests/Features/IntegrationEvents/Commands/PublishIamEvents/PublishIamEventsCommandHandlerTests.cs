using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Features.IntegrationEvents.Commands.PublishIamEvents;

namespace BizConnect.PlatformTenant.UnitTests.Features.IntegrationEvents.Commands.PublishIamEvents;

public sealed class PublishIamEventsCommandHandlerTests
{

    [Fact]
    public async Task ReturnsDispatcherOutcome()
    {
        var transport = new FakeIntegrationTransport();

        var result = await new PublishIamEventsCommandHandler(transport).Handle(new(), default);

        Assert.Equal(transport.DispatchResult, result);
        Assert.Equal(1, transport.Dispatches);
    }
}
