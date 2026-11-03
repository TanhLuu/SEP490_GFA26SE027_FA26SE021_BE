using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.MemberProfiles.Queries;

// FN-030-01 View member list, profile and history (AA)
public sealed class MemberPackageHistoryTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly FakeDocuments _files=new();
    private MemberProfileActions Actions() => new(_store,_actor,new FakeProjections(_store),_files);

    [Fact, UnitCase("FN-030-01", "UTCID03", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN030_01_UTCID03_UsesPurchasedVersionNameAndPaidPeriod()
    {
        TestData.ApprovedBusiness(_store);
        var member = TestData.Member(_store);

        var result = await new MemberPackageHistoryQueryHandler(Actions(), _store).Handle(new(TestData.TenantId, member.MembershipId), default);
        var row = Assert.Single(result);

        Assert.Equal(("Standard", PackageSubscriptionStatus.PAID, member.BillingInvoiceId), (row.PackageName, row.Status, row.BillingInvoiceId));
        Assert.Equal(member.EndsAt, row.EndsAt);
        Assert.Equal(0, _store.Saves);
    }
}
