using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipNotices.Commands.DispatchMembershipOutbox;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipNotices.Commands;

// FN-030-04 Configure renewal reminder policy
public sealed class DispatchMembershipOutboxTests
{

    [Fact, UnitCase("FN-030-04", "UTCID03", "N", Pre = "Membership notices pending", Input = "Dispatch the membership outbox",
        Return = "Messages handed to the publisher once", Exception = "None")]
    public async Task FN030_04_UTCID03_DispatchesThroughTransportPort()
    {
        var publisher = new FakeOutboxPublisher();

        Assert.True(await new DispatchMembershipOutboxCommandHandler(publisher).Handle(new(), default));
        Assert.Equal(1, publisher.Calls);
    }
}
