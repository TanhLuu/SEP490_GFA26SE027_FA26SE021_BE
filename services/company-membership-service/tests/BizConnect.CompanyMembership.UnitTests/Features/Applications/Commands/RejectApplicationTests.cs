using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands;

// FN-025-02 View and review join applications (AA)
public sealed class RejectApplicationTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Reject(MembershipApplication row, string reason = "Not eligible for this association") =>
        new RejectApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, row.ApplicationId, new() { Version = row.Version, Reason = reason }), default);

    [Fact, UnitCase("FN-025-02", "UTCID04", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN025_02_UTCID04_RejectionStoresReasonAndOwnerNotice()
    {
        var row = _w.Seed();

        var result = await Reject(row);

        Assert.Equal((MembershipApplicationStatus.REJECTED, "Not eligible for this association"), (result.Application.Status, result.Application.DecisionReason));
        Assert.Equal(MembershipNotifications.JoinRejectedEvent, Assert.Single(_w.Store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }
}
