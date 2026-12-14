using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.WithdrawApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands.WithdrawApplication;

public sealed class WithdrawApplicationCommandHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Withdraw(MembershipApplication row, long? version = null) =>
        new WithdrawApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(row.ApplicationId, new() { Version = version ?? row.Version }), default);

    [Fact]
    public async Task WithdrawsSubmittedApplication()
    {
        var row = _w.Seed(MembershipApplicationStatus.SUBMITTED);

        var result = await Withdraw(row);

        Assert.Equal((MembershipApplicationStatus.WITHDRAWN, TestData.Now, 3L), (result.Application.Status, result.Application.ReviewedAt, result.Application.Version));
        Assert.Null(result.Application.ReviewedByAccountId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task RequestPastItsReviewDeadlineCannotBeWithdrawn()
    {
        var row = _w.Seed();
        row.ExpiresAt = TestData.Now.AddSeconds(-1);

        await Expect.Failure(() => Withdraw(row), "APPLICATION_EXPIRED", 409);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task DecidedApplicationCannotBeWithdrawn()
    {
        var row = _w.Seed(MembershipApplicationStatus.APPROVED);

        await Expect.Failure(() => Withdraw(row), "INVALID_APPLICATION_TRANSITION");
        Assert.Equal(MembershipApplicationStatus.APPROVED, row.Status);
    }

    [Fact]
    public Task StaleVersionIsRejected()
    {
        var row = _w.Seed(MembershipApplicationStatus.SUBMITTED);
        return Expect.Failure(() => Withdraw(row, version: 99), "CONCURRENCY_CONFLICT");
    }
}
