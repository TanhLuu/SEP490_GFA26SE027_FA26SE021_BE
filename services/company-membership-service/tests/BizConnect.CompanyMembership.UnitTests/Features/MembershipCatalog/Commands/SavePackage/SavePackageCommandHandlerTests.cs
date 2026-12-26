using BizConnect.CompanyMembership.UnitTests.Common;
using Xunit;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog;
using BizConnect.CompanyMembership.Application.Features.MembershipCatalog.Commands.SavePackage;

namespace BizConnect.CompanyMembership.UnitTests.Features.MembershipCatalog.Commands.SavePackage;

/// <summary>
/// Package definitions validate price, billing cycle, allowance bounds and whether the association has the AI assistant. Edits create immutable new versions and cannot change the billing cycle.
/// </summary>
[Trait("Scope", "Core")]
public sealed class SavePackageCommandHandlerTests
{
    private readonly MembershipCatalogWorld _w = new();

    private Task<MembershipPackageView> Save(Guid? id = null, decimal price = 120_000, string cycle = "YEARLY", long? questions = 10) =>
        new SavePackageCommandHandler(_w.Actions(), _w.Store, _w.Actor, _w.Clock, _w.Billing, _w.Quota).Handle(new(TestData.TenantId, id, new()
        {
            Code = "STANDARD",
            Name = "Standard",
            Price = price,
            BillingCycle = cycle,
            AiQuestionsPerMonth = questions,
            ConnectionRequestsPerMonth = 5,
            MeetingRequestsPerMonth = 5,
            MaxOpenBusinessNeeds = 2
        }), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task CreatesCatalogAndImmutableOffer()
    {
        var result = await Save();

        Assert.Equal((1, 120_000m, 10L), (result.CurrentVersion, result.Price, result.AiQuestionsPerMonth));
        var version = Assert.Single(_w.Store.Rows<MembershipPackageVersion>());

        Assert.Equal(result.CurrentVersionId, version.PackageVersionId);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task QuestionsNeedTheAssistantInTheAssociationPlan()
    {
        _w.Quota.Assistant = false;

        await Expect.Failure(() => Save(questions: 6), "AI_ASSISTANT_NOT_INCLUDED", status: 422);
        await Expect.Failure(() => Save(questions: null), "INVALID_PACKAGE_ALLOWANCE", status: 400);
        Assert.Empty(_w.Store.Added);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task EditCreatesNewImmutableVersion()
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
}
