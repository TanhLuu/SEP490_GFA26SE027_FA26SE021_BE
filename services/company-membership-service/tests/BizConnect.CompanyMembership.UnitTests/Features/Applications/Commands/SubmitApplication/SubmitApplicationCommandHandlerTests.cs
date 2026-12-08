using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands.SubmitApplication;

public sealed class SubmitApplicationCommandHandlerTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Submit(MembershipApplication row, long? version = null) =>
        new SubmitApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Tenants).Handle(new(row.ApplicationId, new() { Version = version ?? row.Version }), default);

    [Fact]
    public async Task SubmitsOwnedDraftWithApprovedDossier()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);

        var result = await Submit(row);

        Assert.Equal((MembershipApplicationStatus.SUBMITTED, TestData.Now, 3L), (result.Application.Status, result.Application.SubmittedAt, result.Application.Version));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task SuspendedCompanyCannotApply()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);
        _w.Store.Rows<Company>().Single(c => c.CompanyId == TestData.CompanyId).Status = CompanyStatus.SUSPENDED;

        await Expect.Failure(() => Submit(row), "COMPANY_NOT_ACTIVE");
        Assert.Equal(MembershipApplicationStatus.DRAFT, row.Status);
    }

    [Fact]
    public Task StaleVersionIsRejected()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);
        return Expect.Failure(() => Submit(row, version: 99), "CONCURRENCY_CONFLICT");
    }
}
