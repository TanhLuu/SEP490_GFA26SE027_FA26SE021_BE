using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CreateTenantSupportRequest;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-01 Send a request to the correct handling party
public sealed class CreateTenantSupportRequestTests
{
    private readonly SupportRequestsWorld _w = new();
    public CreateTenantSupportRequestTests()
    {
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.Granted.Add(TenantPermissions.SupportCreate);
    }

    [Fact, UnitCase("FN-018-01", "UTCID04", "N", Pre = "Authenticated association operator with support permission", Input = "New support request",
        Return = "Request, initial message and notice stored together", Exception = "None")]
    public async Task FN018_01_UTCID04_CreatesRequestAndOneNotification()
    {
        var result = await new CreateTenantSupportRequestCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, new("Question", "Please assist")), default);

        Assert.Equal("Question", result.Subject);
        Assert.Equal(result.SupportRequestId, Assert.Single(_w.Store.Requests).SupportRequestId);
        Assert.Single(_w.Store.Messages);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-01", "UTCID05", "N", Pre = "Association is suspended", Input = "Support request",
        Return = "Support remains available", Exception = "None")]
    public async Task FN018_01_UTCID05_SuspendedAssociationCanStillRequestHelp()
    {
        _w.Store.Tenant = TestData.Tenant(TenantStatus.SUSPENDED);

        Assert.Equal(SupportRequestStatus.OPEN, (await new CreateTenantSupportRequestCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, new("Question", "Please assist")), default)).Status);
        Assert.Equal(1, _w.Store.Saves);
    }
}
