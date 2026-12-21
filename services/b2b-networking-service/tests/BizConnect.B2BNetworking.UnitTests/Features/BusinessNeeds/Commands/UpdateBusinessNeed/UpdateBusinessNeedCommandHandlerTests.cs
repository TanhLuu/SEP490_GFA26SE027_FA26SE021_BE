using BizConnect.B2BNetworking.Application.Features.BusinessNeeds;
using BizConnect.B2BNetworking.Application.Features.BusinessNeeds.Commands.UpdateBusinessNeed;
using BizConnect.B2BNetworking.Domain.Entities;
using BizConnect.B2BNetworking.Domain.Enums;
using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.UnitTests.Common;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Features.BusinessNeeds.Commands.UpdateBusinessNeed;

/// <summary>
/// A versioned edit rewrites editable posts. Active posts must keep a valid delivery window; changing scopes
/// on an active post registers/consumes membership allowances for added associations and releases removed ones.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UpdateBusinessNeedCommandHandlerTests
{
    private static readonly BusinessNeedDetails Carton = new("Cần mua 500 thùng carton", "Giao tại Hà Nội trong tháng 11", "BUY", ProductCategoryId: TestData.ProductCategoryId);
    private readonly NetworkWorld _w = new();

    private BusinessNeed Draft(IReadOnlyCollection<Guid>? scopes = null)
    {
        var need = BusinessNeedRules.Create(_w.A, _w.Actor.AccountId!.Value, Carton, scopes ?? [_w.Tenant], TestData.T0);
        _w.Needs.Needs.Add(need);
        return need;
    }

    private BusinessNeed Active(params Guid[] scopes)
    {
        var need = Draft(scopes.Length == 0 ? null : scopes);
        need.Activate(0, TestData.T0);
        return need;
    }

    private Task<BusinessNeedView> Update(BusinessNeed need, BusinessNeedDetails? details = null,
        IReadOnlyCollection<Guid>? scopes = null, long? version = null, Guid? company = null) =>
        new UpdateBusinessNeedCommandHandler(_w.NeedActions())
            .Handle(new UpdateBusinessNeedCommand(company ?? _w.A, need.BusinessNeedId, details ?? Carton, scopes ?? [_w.Tenant], version ?? need.Version), default);

    [Trait("Type", "N")]
    [Fact]
    public async Task OwnerRewritesDraftAndAdvancesVersion()
    {
        var need = Draft();

        var view = await Update(need, Carton with { Title = "Cần mua 800 thùng carton" });

        Assert.Equal(("Cần mua 800 thùng carton", "DRAFT", 1L), (view.Title, view.Status, view.Version));
        Assert.Equal("Cần mua 800 thùng carton", need.Title);
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task AddingScopeOnActivePostConsumesAllowanceAndRegistersExistingReferences()
    {
        var need = Active(_w.Tenant);
        var secondTenant = Guid.NewGuid();
        var reference = Guid.NewGuid();
        _w.Needs.ActiveReferenceIds.Add(reference);

        var view = await Update(need, scopes: [_w.Tenant, secondTenant]);

        Assert.Equal(BusinessNeedStatus.ACTIVE, need.Status);
        Assert.Contains(_w.Tenant, view.AssociationScopeTenantIds);
        Assert.Contains(secondTenant, view.AssociationScopeTenantIds);
        var consumed = Assert.Single(_w.Benefits.ConsumeRequests);
        Assert.Equal((secondTenant, _w.A, "B2B_ACTIVE_BUSINESS_NEED", need.BusinessNeedId.ToString("N")),
            (consumed.TenantId, consumed.CompanyId, consumed.BenefitCode, consumed.SourceReference));
        Assert.Contains(_w.Benefits.Registered, x => x.Tenant == secondTenant && x.Company == _w.A &&
            x.Code == "B2B_ACTIVE_BUSINESS_NEED" && x.References.SequenceEqual(new[] { reference.ToString("N") }));
    }

    [Trait("Type", "N")]
    [Fact]
    public async Task RemovingScopeOnActivePostReleasesAllowanceForRemovedAssociation()
    {
        var first = _w.Tenant;
        var second = Guid.NewGuid();
        var need = Active(first, second);

        var view = await Update(need, scopes: [first]);

        Assert.Equal([first], view.AssociationScopeTenantIds);
        var released = Assert.Single(_w.Benefits.Released);
        Assert.Equal((second, _w.A, "B2B_ACTIVE_BUSINESS_NEED", need.BusinessNeedId.ToString("N")),
            (released.TenantId, released.CompanyId, released.BenefitCode, released.SourceReference));
        Assert.StartsWith("need-release:", released.IdempotencyKey);
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task StaleVersionIsRejectedWithoutChanges()
    {
        var need = Draft();

        await Expect.Failure(() => Update(need, Carton with { Title = "Khác" }, version: 1), "NEED_VERSION_CONFLICT", 409);

        Assert.Equal(("Cần mua 500 thùng carton", 0L), (need.Title, need.Version));
    }

    [Trait("Type", "A")]
    [Fact]
    public async Task ClosedPostCannotBeEdited()
    {
        var need = Active(_w.Tenant);
        need.Close(need.Version, TestData.T0);

        await Expect.Failure(() => Update(need, Carton with { Title = "Khác" }, version: need.Version), "NEED_TERMINAL_STATE", 400);

        Assert.Equal(BusinessNeedStatus.CLOSED, need.Status);
    }
}
