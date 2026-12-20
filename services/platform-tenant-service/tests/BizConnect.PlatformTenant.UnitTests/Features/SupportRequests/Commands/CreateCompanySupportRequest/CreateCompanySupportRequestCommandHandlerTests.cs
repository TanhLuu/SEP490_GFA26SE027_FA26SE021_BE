using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateCompanySupportRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.CreateCompanySupportRequest;

/// <summary>
/// Restrict recipients to associations related to the company and issue one creation notice.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateCompanySupportRequestCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();
    public CreateCompanySupportRequestCommandHandlerTests()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["BUSINESS_OWNER"];
        _w.Actor.Granted.Add(TenantPermissions.SupportCreate);
    }

    [Fact]
    public async Task CreatesRequestAndOneNotification()
    {
        var result = await new CreateCompanySupportRequestCommandHandler(_w.Actor, _w.Clock, _w.Store, _w.Store, _w.Actions()).Handle(new(TestData.CompanyId, new("Question", "Please assist", TestData.TenantId)), default);

        Assert.Equal("Question", result.Subject);
        Assert.Equal(result.SupportRequestId, Assert.Single(_w.Store.Requests).SupportRequestId);
        Assert.Single(_w.Store.Messages);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task UnrelatedAssociationCannotReceiveCompanyRequest()
    {
        _w.Store.RelatedTenants.Clear();

        await Assert.ThrowsAsync<ForbiddenException>(() => new CreateCompanySupportRequestCommandHandler(_w.Actor, _w.Clock, _w.Store, _w.Store, _w.Actions()).Handle(new(TestData.CompanyId, new("Question", "Please assist", TestData.TenantId)), default));
        Assert.Empty(_w.Store.Requests);
        Assert.Equal(0, _w.Store.Saves);
    }
}
