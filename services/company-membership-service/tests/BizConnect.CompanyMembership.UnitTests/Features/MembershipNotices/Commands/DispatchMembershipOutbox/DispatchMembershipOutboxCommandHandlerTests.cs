using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.DispatchMembershipOutbox;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipNotices.Commands.DispatchMembershipOutbox;

public sealed class DispatchMembershipOutboxCommandHandlerTests
{

    [Fact]
    public async Task DispatchesThroughTransportPort()
    {
        var publisher = new FakeOutboxPublisher();

        Assert.True(await new DispatchMembershipOutboxCommandHandler(publisher).Handle(new(), default));
        Assert.Equal(1, publisher.Calls);
    }
}
