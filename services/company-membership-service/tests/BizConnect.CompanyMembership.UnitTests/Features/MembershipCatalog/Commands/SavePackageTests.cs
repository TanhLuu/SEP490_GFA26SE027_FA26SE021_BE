using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Commands;

// FN-027-01 Create and edit membership packages, benefits
public sealed class SavePackageTests
{
    private readonly MembershipCatalogWorld _w = new();

    private Task<MembershipPackageView> Save(Guid? id = null, decimal price = 120_000, string cycle = "YEARLY", long questions = 10) =>
        new SavePackageCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Quota).Handle(new(TestData.TenantId, id, new() { Code = "STANDARD", Name = "Standard", Price = price, BillingCycle = cycle, AiQuestionsPerMonth = questions, ConnectionRequestsPerMonth = 5, MeetingRequestsPerMonth = 5, MaxOpenBusinessNeeds = 2 }), default);

    [Fact, UnitCase("FN-027-01", "UTCID01", "N", Pre = "AA manages packages", Input = "Create package price 120,000, 10 AI questions per month",
        Return = "Package with version 1 created", Exception = "None")]
    public async Task FN027_01_UTCID01_CreatesCatalogAndImmutableOffer()
    {
        var result = await Save();

        Assert.Equal((1, 120_000m, 10L), (result.CurrentVersion, result.Price, result.AiQuestionsPerMonth));
        var version = Assert.Single(_w.Store.Rows<MembershipPackageVersion>());

        Assert.Equal(result.CurrentVersionId, version.PackageVersionId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-027-01", "UTCID05", "A", Pre = "YEARLY package exists", Input = "Save it as MONTHLY",
        Return = "No new version", Exception = "BusinessException 409 PACKAGE_CYCLE_IMMUTABLE")]
    public async Task FN027_01_UTCID05_BillingCycleCannotChangeForExistingPackage()
    {
        var package = TestData.Package(_w.Store);

        await Expect.Failure(() => Save(package.PackageId, cycle: "MONTHLY"), "PACKAGE_CYCLE_IMMUTABLE");
        Assert.Single(_w.Store.Rows<MembershipPackageVersion>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-027-01", "UTCID08", "B", Pre = "SaaS allowance ceiling 5", Input = "Membership allowance 6",
        Return = "No excessive package sold", Exception = "BusinessException:422")]
    public async Task FN027_01_UTCID08_QuestionsCannotExceedPurchasedSaasCeiling()
    {
        _w.Quota.Questions = 5;

        await Expect.Failure(() => Save(questions: 6), "AI_QUESTIONS_EXCEED_SAAS_LIMIT", status: 422);
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-027-01", "UTCID04", "N", Pre = "YEARLY package with version 1", Input = "Same package, new price 150,000 VND",
        Return = "Version 2 becomes current; version 1 kept unchanged for sold terms", Exception = "None")]
    public async Task FN027_01_UTCID04_EditCreatesNewImmutableVersion()
    {
        var package = TestData.Package(_w.Store);
        var first = Assert.Single(_w.Store.Rows<MembershipPackageVersion>());
        var firstPrice = first.Price;

        var result = await Save(package.PackageId, price: 150_000);

        Assert.Equal(150_000m, result.Price);
        Assert.NotEqual(first.PackageVersionId, result.CurrentVersionId);
        Assert.Equal(2, _w.Store.Rows<MembershipPackageVersion>().Count());
        Assert.Equal(firstPrice, first.Price);
    }

    [Fact, UnitCase("FN-027-01", "UTCID06", "A", Pre = "Association administrator", Input = "Billing cycle WEEKLY",
        Return = "No package", Exception = "BusinessException:400 INVALID_PACKAGE_CYCLE")]
    public async Task FN027_01_UTCID06_UnsupportedCycleIsRejected()
    {
        await Expect.Failure(() => Save(cycle: "WEEKLY"), "INVALID_PACKAGE_CYCLE");
        Assert.Empty(_w.Store.Rows<MembershipPackageVersion>());
    }

    [Fact, UnitCase("FN-027-01", "UTCID07", "A", Pre = "Association administrator", Input = "AI questions per month -1",
        Return = "No package", Exception = "BusinessException:400 INVALID_PACKAGE_ALLOWANCE")]
    public async Task FN027_01_UTCID07_NegativeAllowanceIsRejected()
    {
        await Expect.Failure(() => Save(questions: -1), "INVALID_PACKAGE_ALLOWANCE");
        Assert.Empty(_w.Store.Rows<MembershipPackageVersion>());
    }

    [Fact, UnitCase("FN-027-01", "UTCID09", "B", Pre = "Price must be 1,000–50,000,000 VND", Input = "Price 999 VND, then 1,000 VND",
        Return = "999 rejected; 1,000 saved", Exception = "BusinessException:400 PACKAGE_PRICE_OUT_OF_RANGE for 999")]
    public async Task FN027_01_UTCID09_PriceLowerBoundary()
    {
        await Expect.Failure(() => Save(price: 999), "PACKAGE_PRICE_OUT_OF_RANGE");

        var result = await Save(price: 1_000);

        Assert.Equal(1_000m, result.Price);
    }
}
