using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyAssociationSupportAction;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.ApplyAssociationSupportAction;

/// <summary>
/// Check support permission for staff replies and record the resulting notification.
/// </summary>
[Trait("Scope", "Core")]
public sealed class ApplyAssociationSupportActionCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public ApplyAssociationSupportActionCommandHandlerTests()
    {
        _w.Actor.IsSuperAdmin = false; _w.Actor.Roles = ["ASSOCIATION_ADMIN"]; _w.Actor.Granted.UnionWith([TenantPermissions.SupportRead, TenantPermissions.SupportCreate]);
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now, TestData.TenantId);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Apply(string action = "REPLY") =>
        new ApplyAssociationSupportActionCommandHandler(_w.Store, _w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, _request.SupportRequestId, action, new(Guid.NewGuid(), _request.Version, "Reply")), default);

    [Fact]
    public async Task RecordsAuthorizedReplyAndNotice()
    {
        var result = await Apply();

        Assert.Equal((SupportRequestStatus.IN_PROGRESS, 1L), (result.Status, result.Version));
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task StaffWithSupportPermissionReplies()
    {
        _w.Actor.Roles = ["CUSTOM"];

        var result = await Apply();

        Assert.Equal(SupportRequestStatus.IN_PROGRESS, result.Status);
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
    }
}
