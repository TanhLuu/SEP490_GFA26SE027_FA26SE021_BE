using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Commands.DispatchInvitationOutbox;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipInvitations.Commands;

// FN-026-01 Send, view and cancel membership invitations
public sealed class DispatchInvitationOutboxTests
{

    [Fact, UnitCase("FN-026-01", "UTCID03", "N", Pre = "Invitation messages pending", Input = "Dispatch the invitation outbox",
        Return = "Messages handed to the publisher once", Exception = "None")]
    public async Task FN026_01_UTCID03_DispatchesThroughTransportPort()
    {
        var publisher = new FakeOutboxPublisher();

        Assert.True(await new DispatchInvitationOutboxCommandHandler(publisher).Handle(new(), default));
        Assert.Equal(1, publisher.Calls);
    }
}
