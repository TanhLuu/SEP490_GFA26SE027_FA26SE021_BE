using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.WithdrawApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands;

// FN-025-03 Withdraw a membership application
public sealed class WithdrawApplicationTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Withdraw(MembershipApplication row, long? version = null) =>
        new WithdrawApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock).Handle(new(row.ApplicationId, new() { Version = version ?? row.Version }), default);

    [Fact, UnitCase("FN-025-03", "UTCID01", "N", Pre = "Own application SUBMITTED, not yet reviewed", Input = "Withdraw the application",
        Return = "Application WITHDRAWN at the current time, version 3", Exception = "None")]
    public async Task FN025_03_UTCID01_WithdrawsSubmittedApplication()
    {
        var row = _w.Seed(MembershipApplicationStatus.SUBMITTED);

        var result = await Withdraw(row);

        Assert.Equal((MembershipApplicationStatus.WITHDRAWN, TestData.Now, 3L), (result.Application.Status, result.Application.ReviewedAt, result.Application.Version));
        Assert.Null(result.Application.ReviewedByAccountId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-025-03", "UTCID02", "N", Pre = "Own draft application", Input = "Withdraw the application",
        Return = "Application WITHDRAWN", Exception = "None")]
    public async Task FN025_03_UTCID02_WithdrawsDraft()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);

        var result = await Withdraw(row);

        Assert.Equal(MembershipApplicationStatus.WITHDRAWN, result.Application.Status);
    }

    [Fact, UnitCase("FN-025-03", "UTCID03", "A", Pre = "Own application already APPROVED", Input = "Withdraw the application",
        Return = "Application stays APPROVED", Exception = "BusinessException:409 INVALID_APPLICATION_TRANSITION")]
    public async Task FN025_03_UTCID03_DecidedApplicationCannotBeWithdrawn()
    {
        var row = _w.Seed(MembershipApplicationStatus.APPROVED);

        await Expect.Failure(() => Withdraw(row), "INVALID_APPLICATION_TRANSITION");
        Assert.Equal(MembershipApplicationStatus.APPROVED, row.Status);
    }

    [Fact, UnitCase("FN-025-03", "UTCID04", "A", Pre = "Own application SUBMITTED; caller holds an older version", Input = "Withdraw with version 1",
        Return = "Application stays SUBMITTED", Exception = "BusinessException:409 CONCURRENCY_CONFLICT")]
    public async Task FN025_03_UTCID04_StaleVersionIsRejected()
    {
        var row = _w.Seed(MembershipApplicationStatus.SUBMITTED);

        await Expect.Failure(() => Withdraw(row, 1), "CONCURRENCY_CONFLICT");
        Assert.Equal(MembershipApplicationStatus.SUBMITTED, row.Status);
    }
}
