using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DispatchInvitationOutbox;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands.DispatchInvitationOutbox;

public sealed class DispatchInvitationOutboxCommandHandlerTests
{

    [Fact]
    public async Task DispatchesThroughTransportPort()
    {
        var publisher = new FakeOutboxPublisher();

        Assert.True(await new DispatchInvitationOutboxCommandHandler(publisher).Handle(new(), default));
        Assert.Equal(1, publisher.Calls);
    }
}
