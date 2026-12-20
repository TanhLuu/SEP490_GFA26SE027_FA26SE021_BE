using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateTenantSupportRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.CreateTenantSupportRequest;

/// <summary>
/// Record one support request and one notification for the requesting association.
/// </summary>
[Trait("Scope", "Core")]
public sealed class CreateTenantSupportRequestCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();
    public CreateTenantSupportRequestCommandHandlerTests()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.Granted.Add(TenantPermissions.SupportCreate);
    }

    [Fact]
    public async Task CreatesRequestAndOneNotification()
    {
        var result = await new CreateTenantSupportRequestCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, new("Question", "Please assist")), default);

        Assert.Equal("Question", result.Subject);
        Assert.Equal(result.SupportRequestId, Assert.Single(_w.Store.Requests).SupportRequestId);
        Assert.Single(_w.Store.Messages);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }
}
