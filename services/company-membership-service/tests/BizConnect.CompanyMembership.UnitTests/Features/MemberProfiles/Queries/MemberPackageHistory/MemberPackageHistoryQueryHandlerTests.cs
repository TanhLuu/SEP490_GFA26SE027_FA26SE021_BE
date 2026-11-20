using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles;
using BizConnect.CompanyMembership.Application.Features.MemberProfiles.Queries.MemberPackageHistory;

namespace BizConnect.CompanyMembership.UnitTests.Features.MemberProfiles.Queries.MemberPackageHistory;

public sealed class MemberPackageHistoryQueryHandlerTests
{
    private readonly FakeCompanyStore _store=new();
    private readonly TestActor _actor=new();
    private readonly FakeDocuments _files=new();
    private MemberProfileActions Actions() => new(_store,_actor,new FakeProjections(_store),_files);

    [Fact]
    public async Task UsesPurchasedVersionNameAndPaidPeriod()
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
