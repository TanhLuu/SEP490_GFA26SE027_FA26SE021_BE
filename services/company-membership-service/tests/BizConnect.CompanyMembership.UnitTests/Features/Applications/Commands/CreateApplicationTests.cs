using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.Applications.Commands.CreateApplication;

namespace BizConnect.CompanyMembership.UnitTests.Features.Applications.Commands;

// FN-025-01 View options and submit a membership application
public sealed class CreateApplicationTests
{
    private readonly MembershipApplicationWorld _w = new();

    private Task<MembershipApplicationView> Create() =>
        new CreateApplicationCommandHandler(_w.Actions(), _w.Store).Handle(new(TestData.CompanyId, new() { TenantId = TestData.TenantId }), default);

    [Fact, UnitCase("FN-025-01", "UTCID01", "N", Pre = "Company with an approved business registration", Input = "Create a join application",
        Return = "Draft application created with the approved registration attached", Exception = "None")]
    public async Task FN025_01_UTCID01_CreatesDraftFromApprovedBusinessIdentity()
    {
        TestData.ApprovedBusiness(_w.Store);

        var result = await Create();

        Assert.Equal((MembershipApplicationStatus.DRAFT, TestData.CompanyId), (result.Application.Status, result.Company.CompanyId));
        Assert.NotNull(result.ApprovedBusinessRegistration);
        Assert.Single(_w.Store.Rows<MembershipApplication>());
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-025-01", "UTCID05", "A", Pre = "Company already has an open application", Input = "Create another application",
        Return = "No second draft; nothing saved", Exception = "BusinessException 409 MEMBERSHIP_APPLICATION_ALREADY_EXISTS")]
    public async Task FN025_01_UTCID05_DuplicateOpenApplicationIsRejected()
    {
        _w.Seed();

        await Expect.Failure(() => Create(), "MEMBERSHIP_APPLICATION_ALREADY_EXISTS");
        Assert.Single(_w.Store.Rows<MembershipApplication>());
        Assert.Equal(0, _w.Store.Saves);
    }
}
