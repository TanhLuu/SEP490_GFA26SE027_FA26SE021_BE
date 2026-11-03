using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.CompanyOwnership.Commands.DispatchCompanyOwnerOutbox;

namespace BizConnect.CompanyMembership.UnitTests.Features.CompanyOwnership.Commands;

// FN-019-04 Publish approved company ownership events
public sealed class DispatchCompanyOwnerOutboxTests
{

    [Fact, UnitCase("FN-019-04", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN019_04_UTCID01_DispatchesThroughTransportPort()
    {
        var publisher = new FakeOutboxPublisher();

        Assert.True(await new DispatchCompanyOwnerOutboxCommandHandler(publisher).Handle(new(), default));
        Assert.Equal(1, publisher.Calls);
    }
}
