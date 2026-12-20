using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Queries.GetCompanySupportRequest;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Queries.GetCompanySupportRequest;

/// <summary>
/// Check company ownership before returning the support request.
/// </summary>
[Trait("Scope", "Core")]
public sealed class GetCompanySupportRequestQueryHandlerTests
{
    private readonly SupportRequestsWorld _w = new();

    [Fact]
    public async Task ReturnsRequestForCompanyOwner()
    {
        var companyId = Guid.NewGuid();
        var req = SupportRequestRules.Create(TestData.TenantId, companyId, "Question", "Please assist", TestData.Now);
        req.RequesterCompanyId = companyId;
        _w.Store.Requests.Add(req);

        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["BUSINESS_OWNER"];
        _w.Actor.CompanyId = companyId;

        var handler = new GetCompanySupportRequestQueryHandler(_w.Store, _w.Actor);
        var res = await handler.Handle(new(companyId, req.SupportRequestId), default);

        Assert.NotNull(res);
        Assert.Equal(req.SupportRequestId, res.SupportRequestId);
    }

    [Fact]
    public async Task NonCompanyOwnerThrowsForbidden()
    {
        _w.Actor.IsSuperAdmin = true;
        var handler = new GetCompanySupportRequestQueryHandler(_w.Store, _w.Actor);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => handler.Handle(new(Guid.NewGuid(), Guid.NewGuid()), default));
    }
}
