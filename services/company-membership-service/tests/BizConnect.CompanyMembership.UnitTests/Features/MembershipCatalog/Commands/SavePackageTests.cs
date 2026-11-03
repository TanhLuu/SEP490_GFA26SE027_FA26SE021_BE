using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Commands;

// FN-027-01 Create and edit membership packages and benefits (AA)
public sealed class SavePackageTests
{
    private readonly MembershipCatalogWorld _w = new();

    private Task<MembershipPackageView> Save(Guid? id = null, decimal price = 120_000, string cycle = "YEARLY", long questions = 10) =>
        new SavePackageCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Quota).Handle(new(TestData.TenantId, id, new() { Code = "STANDARD", Name = "Standard", Price = price, BillingCycle = cycle, AiQuestionsPerMonth = questions, ConnectionRequestsPerMonth = 5, MeetingRequestsPerMonth = 5, MaxOpenBusinessNeeds = 2 }), default);

    [Fact, UnitCase("FN-027-01", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN027_01_UTCID01_CreatesCatalogAndImmutableOffer()
    {
        var result = await Save();

        Assert.Equal((1, 120_000m, 10L), (result.CurrentVersion, result.Price, result.AiQuestionsPerMonth));
        var version = Assert.Single(_w.Store.Rows<MembershipPackageVersion>());

        Assert.Equal(result.CurrentVersionId, version.PackageVersionId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-027-01", "UTCID02", "A", Pre = "Valid stored state", Input = "MONTHLY replacement of YEARLY package",
        Return = "No replacement", Exception = "BusinessException:409")]
    public async Task FN027_01_UTCID02_BillingCycleCannotChangeForExistingPackage()
    {
        var package = TestData.Package(_w.Store);

        await Expect.Failure(() => Save(package.PackageId, cycle: "MONTHLY"), "PACKAGE_CYCLE_IMMUTABLE");
        Assert.Single(_w.Store.Rows<MembershipPackageVersion>());
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-027-01", "UTCID03", "B", Pre = "SaaS allowance ceiling 5", Input = "Membership allowance 6",
        Return = "No excessive package sold", Exception = "BusinessException:422")]
    public async Task FN027_01_UTCID03_QuestionsCannotExceedPurchasedSaasCeiling()
    {
        _w.Quota.Questions = 5;

        await Expect.Failure(() => Save(questions: 6), "AI_QUESTIONS_EXCEED_SAAS_LIMIT", status: 422);
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }
}
