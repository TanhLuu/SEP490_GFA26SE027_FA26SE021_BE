using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.WithdrawApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands.WithdrawApplication;

/// <summary>
/// Only an open application owned by the company can be withdrawn; expired or decided requests remain unchanged.
/// </summary>
[Trait("Scope", "Core")]
public sealed class WithdrawApplicationCommandHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Withdraw(MembershipApplication row, long? version = null) =>
        new WithdrawApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(row.ApplicationId, new() { Version = version ?? row.Version }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task WithdrawsSubmittedApplication()
    {
        var row = _w.Seed(MembershipApplicationStatus.SUBMITTED);

        var result = await Withdraw(row);

        Assert.Equal((MembershipApplicationStatus.WITHDRAWN, TestData.Now, 3L), (result.Application.Status, result.Application.ReviewedAt, result.Application.Version));
        Assert.Null(result.Application.ReviewedByAccountId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task DecidedApplicationCannotBeWithdrawn()
    {
        var row = _w.Seed(MembershipApplicationStatus.APPROVED);

        await Expect.Failure(() => Withdraw(row), "INVALID_APPLICATION_TRANSITION");
        Assert.Equal(MembershipApplicationStatus.APPROVED, row.Status);
    }
}
