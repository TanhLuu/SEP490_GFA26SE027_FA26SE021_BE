using BizConnect.B2BNetworking.Application.Behaviors;
using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Application.Features.Directory;
using BizConnect.B2BNetworking.Application.Features.Directory.Queries.SearchCompanies;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.MeasurementUnits.Queries.ListMeasurementUnits;
using BizConnect.B2BNetworking.Application.Features.Networking;
using BizConnect.B2BNetworking.Application.Features.Networking.Commands.RequestConnection;
using BizConnect.B2BNetworking.UnitTests.Common;
using BizConnect.Testing;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests.Behaviors;

/// <summary>B2B package gate and company authority checks that run before every B2B handler.</summary>
public sealed class PipelineBehaviorTests
{
    private readonly Guid _a = Guid.NewGuid();
    private readonly Guid _b = Guid.NewGuid();
    private bool _ran;

    private Task<T> Next<T>() { _ran = true; return Task.FromResult<T>(default!); }

    // FN-032-01 Search companies in the association
    [Fact, UnitCase("FN-032-01", "UTCID05", "A", Pre = "Association has no B2B package", Input = "search companies", Return = "Blocked before the handler runs",
        Exception = "RequestFailure 403 B2B_PACKAGE_REQUIRED")]
    public async Task FN032_01_UTCID05_DirectoryNeedsPackage()
    {
        var behavior = new B2BPackageBehavior<SearchCompaniesQuery, PagedResult<CompanyView>>(new PackageAccess(enabled: false));

        await Expect.Failure(() => behavior.Handle(new SearchCompaniesQuery(Guid.NewGuid()), _ => Next<PagedResult<CompanyView>>(), default), "B2B_PACKAGE_REQUIRED");
        Assert.False(_ran);
    }

    // FN-042-02 Look up and choose measurement units
    [Fact, UnitCase("FN-042-02", "UTCID04", "N", Pre = "Association has no B2B package", Input = "list measurement units", Return = "Allowed (catalog is not a B2B package feature)")]
    public async Task FN042_02_UTCID04_UnitCatalogSkipsPackage()
    {
        var package = new PackageAccess(enabled: false);
        var behavior = new B2BPackageBehavior<ListMeasurementUnitsQuery, PagedResult<MeasurementUnitItem>>(package);

        await behavior.Handle(new ListMeasurementUnitsQuery(null, null, 1, 20, false), _ => Next<PagedResult<MeasurementUnitItem>>(), default);

        Assert.True(_ran);
        Assert.Equal(0, package.Checks);
    }

    // FN-038-01 Send or withdraw a connection request
    [Fact, UnitCase("FN-038-01", "UTCID05", "A", Pre = "Target company B is suspended", Input = "A requests a connection to B", Return = "Blocked before the handler runs",
        Exception = "RequestFailure 403 ACTIVE_COMPANY_REQUIRED")]
    public async Task FN038_01_UTCID05_TargetMustBeActive()
    {
        var authority = new Authority(active: false);
        var behavior = new CompanyAuthorityBehavior<RequestConnectionCommand, ConnectionView>(TestActor.Owner(_a), authority);

        await Expect.Failure(() => behavior.Handle(new RequestConnectionCommand(_a, _b, Guid.NewGuid(), "DIRECT"), _ => Next<ConnectionView>(), default), "ACTIVE_COMPANY_REQUIRED");
        Assert.Equal([_b], authority.Refreshed);
        Assert.False(_ran);
    }

    [Fact, UnitCase("FN-038-01", "UTCID06", "A", Pre = "Caller owns company A", Input = "request sent as company C", Return = "Refused", Exception = "RequestFailure 403 COMPANY_CONTEXT_MISMATCH")]
    public async Task FN038_01_UTCID06_CallerMustActForOwnCompany()
    {
        var behavior = new CompanyAuthorityBehavior<RequestConnectionCommand, ConnectionView>(TestActor.Owner(_a), new Authority());

        await Expect.Failure(() => behavior.Handle(new RequestConnectionCommand(Guid.NewGuid(), _b, Guid.NewGuid(), "DIRECT"), _ => Next<ConnectionView>(), default), "COMPANY_CONTEXT_MISMATCH");
        Assert.False(_ran);
    }
}
