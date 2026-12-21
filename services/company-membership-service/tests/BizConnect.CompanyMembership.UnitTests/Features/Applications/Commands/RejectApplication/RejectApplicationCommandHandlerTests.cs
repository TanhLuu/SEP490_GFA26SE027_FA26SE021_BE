using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.RejectApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands.RejectApplication;

/// <summary>
/// Rejecting an application requires a reason, closes the request once and notifies the company owner.
/// </summary>
[Trait("Scope", "Core")]
public sealed class RejectApplicationCommandHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Reject(MembershipApplication row, string reason = "Not eligible for this association") =>
        new RejectApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(TestData.TenantId, row.ApplicationId, new() { Version = row.Version, Reason = reason }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task RejectionStoresReasonAndOwnerNotice()
    {
        var row = _w.Seed();

        var result = await Reject(row);

        Assert.Equal((MembershipApplicationStatus.REJECTED, "Not eligible for this association"), (result.Application.Status, result.Application.DecisionReason));
        Assert.Equal(MembershipNotifications.JoinRejectedEvent, Assert.Single(_w.Store.Rows<OutboxMessage>()).EventType);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task RejectionNeedsReason()
    {
        var row = _w.Seed();

        await Expect.Failure(() => Reject(row, "  "), "REASON_REQUIRED");
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, row.Status);
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DecidedApplicationCannotBeRejectedAgain()
    {
        var row = _w.Seed(MembershipApplicationStatus.REJECTED);

        await Expect.Failure(() => Reject(row), "INVALID_APPLICATION_TRANSITION");
        Assert.Empty(_w.Store.Rows<OutboxMessage>());
    }
}
