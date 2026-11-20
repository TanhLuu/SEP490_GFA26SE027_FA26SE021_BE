using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox;

namespace BizConnect.CompanyMembership.UnitTests.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox;

public sealed class DispatchCompanyOwnerOutboxCommandHandlerTests
{

    [Fact]
    public async Task DispatchesThroughTransportPort()
    {
        var publisher = new FakeOutboxPublisher();

        Assert.True(await new DispatchCompanyOwnerOutboxCommandHandler(publisher).Handle(new(), default));
        Assert.Equal(1, publisher.Calls);
    }
}
