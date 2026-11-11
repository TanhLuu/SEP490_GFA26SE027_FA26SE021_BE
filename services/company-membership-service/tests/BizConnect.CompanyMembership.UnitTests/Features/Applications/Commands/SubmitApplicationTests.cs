using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.SubmitApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands;

// FN-025-01 View options and submit a membership application
public sealed class SubmitApplicationTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Submit(MembershipApplication row, long? version = null) =>
        new SubmitApplicationCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Tenants).Handle(new(row.ApplicationId, new() { Version = version ?? row.Version }), default);

    [Fact, UnitCase("FN-025-01", "UTCID02", "N", Pre = "Own draft application with an approved dossier", Input = "Submit the application",
        Return = "Application SUBMITTED at the current time, version 3", Exception = "None")]
    public async Task FN025_01_UTCID02_SubmitsOwnedDraftWithApprovedDossier()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);

        var result = await Submit(row);

        Assert.Equal((MembershipApplicationStatus.SUBMITTED, TestData.Now, 3L), (result.Application.Status, result.Application.SubmittedAt, result.Application.Version));
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-025-01", "UTCID06", "A", Pre = "Draft application; company SUSPENDED", Input = "Submit the application",
        Return = "Application stays DRAFT", Exception = "BusinessException:409 COMPANY_NOT_ACTIVE")]
    public async Task FN025_01_UTCID06_SuspendedCompanyCannotApply()
    {
        var row = _w.Seed(MembershipApplicationStatus.DRAFT);
        _w.Store.Rows<Company>().Single(c => c.CompanyId == TestData.CompanyId).Status = CompanyStatus.SUSPENDED;

        await Expect.Failure(() => Submit(row), "COMPANY_NOT_ACTIVE");
        Assert.Equal(MembershipApplicationStatus.DRAFT, row.Status);
    }
}
