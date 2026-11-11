using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox;

namespace BizConnect.CompanyMembership.UnitTests.Features.CompanyOwnership.Commands;

// FN-019-03 Receive, request additional information or approve
public sealed class DispatchCompanyOwnerOutboxTests
{

    [Fact, UnitCase("FN-019-03", "UTCID02", "N", Pre = "Company-owner change messages pending", Input = "Dispatch the owner outbox",
        Return = "Messages handed to the publisher once", Exception = "None")]
    public async Task FN019_03_UTCID02_DispatchesThroughTransportPort()
    {
        var publisher = new FakeOutboxPublisher();

        Assert.True(await new DispatchCompanyOwnerOutboxCommandHandler(publisher).Handle(new(), default));
        Assert.Equal(1, publisher.Calls);
    }
}
