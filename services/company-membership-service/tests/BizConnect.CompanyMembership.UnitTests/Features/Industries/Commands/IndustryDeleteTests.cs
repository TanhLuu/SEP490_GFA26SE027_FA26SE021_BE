using BizConnect.CompanyMembership.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Application.Features.Industries;
using BizConnect.CompanyMembership.Application.Features.Industries.Commands.IndustryDelete;

namespace BizConnect.CompanyMembership.UnitTests.Features.Industries.Commands;

// FN-023-02 Delete an industry conditionally
public sealed class IndustryDeleteTests
{
    private readonly FakeCompanyStore _store = new();
    private readonly TestActor _actor = new();
    private readonly TestClock _clock = new();
    private IndustryCatalogActions Actions() => new(_store,_actor,_clock,_store);

    private Task Delete(Guid id) => new IndustryDeleteCommandHandler(Actions(), _store, _actor, _store).Handle(new(id), default);

    [Fact, UnitCase("FN-023-02", "UTCID01", "N", Pre = "Valid stored state", Input = "Valid request",
        Return = "Expected result and side effects", Exception = "None")]
    public async Task FN023_02_UTCID01_DeletesUnusedIndustry()
    {
        var row = _store.Seed(TestData.Industry());

        await Delete(row.IndustryId);

        Assert.Empty(_store.Rows<Industry>());
        Assert.Single(_store.Removed);
        Assert.Equal(1, _store.Saves);
    }

    [Fact, UnitCase("FN-023-02", "UTCID02", "A", Pre = "A company uses this industry", Input = "Valid request",
        Return = "Industry retained", Exception = "BusinessException:409")]
    public async Task FN023_02_UTCID02_UsedIndustryCannotBeDeleted()
    {
        var row = _store.Seed(TestData.Industry());
        _store.Seed(new CompanyIndustry { CompanyId = TestData.CompanyId, IndustryId = row.IndustryId });

        await Expect.Failure(() => Delete(row.IndustryId), "INDUSTRY_IN_USE");
        Assert.Single(_store.Rows<Industry>());
        Assert.Empty(_store.Removed);
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-023-02", "UTCID03", "A", Pre = "Caller is not a Super Admin", Input = "Delete an unused industry",
        Return = "Industry retained", Exception = "BusinessException:403 SUPER_ADMIN_REQUIRED")]
    public async Task FN023_02_UTCID03_OnlySuperAdminDeletes()
    {
        var row = _store.Seed(TestData.Industry());
        _actor.SuperAdmin = false;

        await Expect.Failure(() => Delete(row.IndustryId), "SUPER_ADMIN_REQUIRED", 403);
        Assert.Single(_store.Rows<Industry>());
        Assert.Equal(0, _store.Saves);
    }

    [Fact, UnitCase("FN-023-02", "UTCID04", "A", Pre = "Catalog has one industry", Input = "Unknown industry id",
        Return = "Nothing removed", Exception = "BusinessException:404 INDUSTRY_NOT_FOUND")]
    public async Task FN023_02_UTCID04_UnknownIndustryIsNotFound()
    {
        _store.Seed(TestData.Industry());

        await Expect.Failure(() => Delete(Guid.NewGuid()), "INDUSTRY_NOT_FOUND", 404);
        Assert.Empty(_store.Removed);
        Assert.Equal(0, _store.Saves);
    }
}
