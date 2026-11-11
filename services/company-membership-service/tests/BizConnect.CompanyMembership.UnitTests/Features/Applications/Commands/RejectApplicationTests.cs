using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands;

// FN-025-02 View and review membership applications
public sealed class RejectApplicationTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Reject(MembershipApplication row, string reason = "Not eligible for this association") =>
        new RejectApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, row.ApplicationId, new() { Version = row.Version, Reason = reason }), default);

    [Fact, UnitCase("FN-025-02", "UTCID02", "N", Pre = "Application SUBMITTED", Input = "AA rejects with reason 'Not eligible for this association'",
        Return = "Application REJECTED with the reason; owner notice queued", Exception = "None")]
    public async Task FN025_02_UTCID02_RejectionStoresReasonAndOwnerNotice()
    {
        var row = _w.Seed();

        var result = await Reject(row);

        Assert.Equal((MembershipApplicationStatus.REJECTED, "Not eligible for this association"), (result.Application.Status, result.Application.DecisionReason));
        Assert.Equal(MembershipNotifications.JoinRejectedEvent, Assert.Single(_w.Store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-025-02", "UTCID05", "A", Pre = "SUBMITTED application", Input = "Reject with a blank reason",
        Return = "Application stays SUBMITTED; no notice", Exception = "BusinessException:400 REASON_REQUIRED")]
    public async Task FN025_02_UTCID05_RejectionNeedsReason()
    {
        var row = _w.Seed();

        await Expect.Failure(() => Reject(row, "  "), "REASON_REQUIRED");
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, row.Status);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }

    [Fact, UnitCase("FN-025-02", "UTCID06", "A", Pre = "Application already REJECTED", Input = "Reject again",
        Return = "No second notice", Exception = "BusinessException:409 INVALID_APPLICATION_TRANSITION")]
    public async Task FN025_02_UTCID06_DecidedApplicationCannotBeRejectedAgain()
    {
        var row = _w.Seed(MembershipApplicationStatus.REJECTED);

        await Expect.Failure(() => Reject(row), "INVALID_APPLICATION_TRANSITION");
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }
}
