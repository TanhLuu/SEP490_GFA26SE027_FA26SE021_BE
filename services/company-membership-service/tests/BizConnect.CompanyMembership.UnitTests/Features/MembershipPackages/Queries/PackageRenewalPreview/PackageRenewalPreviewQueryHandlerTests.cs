using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages.Queries.PackageRenewalPreview;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipPackages.Queries.PackageRenewalPreview;

public sealed class PackageRenewalPreviewQueryHandlerTests
{
    private readonly MembershipPurchaseWorld _w = new();
    private Membership ActiveMember() { TestData.ApprovedBusiness(_w.Store); return TestData.Member(_w.Store); }
    private MembershipPackageVersion Offer => _w.Store.Rows<MembershipPackageVersion>().OrderByDescending(v => v.Version).First();
    private MembershipPackageVersion Successor()
    {
        var package = _w.Store.Rows<MembershipPackage>().Single();
        var next = _w.Store.Seed(new MembershipPackageVersion { PackageVersionId = Guid.NewGuid(), PackageId = package.PackageId, Version = 2, Name = package.Name, Price = 120_000, BillingCycle = "YEARLY", AiQuestionsPerMonth = 20, ConnectionRequestsPerMonth = 5, MeetingRequestsPerMonth = 5, MaxOpenBusinessNeeds = 2, CreatedAt = TestData.Now });
        package.Price = next.Price; package.CurrentVersionId = next.PackageVersionId; package.CurrentVersion = 2; return next;
    }

    private Task<MembershipRenewalPreview> Preview(Guid companyId, Guid memberId) =>
        new PackageRenewalPreviewQueryHandler(_w.Actions(), _w.Store, _w.Clock, _w.Tenants, _w.Members()).Handle(new(companyId, memberId), default);

    [Fact]
    public async Task ComparesPurchasedAndLatestOfferWithoutWriting()
    {
        var member = ActiveMember();
        Successor();

        var result = await Preview(TestData.CompanyId, member.MembershipId);

        Assert.Equal(2, result.RenewalConfiguration.Version);
        Assert.Equal(120_000, result.RenewalConfiguration.Price);
        Assert.True(result.PriceChanged);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task MissingMembershipThrowsNotFound()
    {
        TestData.ApprovedBusiness(_w.Store);
        await Expect.Failure(() => Preview(TestData.CompanyId, Guid.NewGuid()), "MEMBERSHIP_NOT_FOUND");
    }
}
