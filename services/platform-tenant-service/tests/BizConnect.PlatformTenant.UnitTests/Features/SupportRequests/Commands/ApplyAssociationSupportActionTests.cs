using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyAssociationSupportAction;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-03 Exchange and add photos
public sealed class ApplyAssociationSupportActionTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public ApplyAssociationSupportActionTests()
    {
        _w.Actor.IsSuperAdmin = false; _w.Actor.Roles = ["ASSOCIATION_ADMIN"]; _w.Actor.Granted.UnionWith([TenantPermissions.SupportRead, TenantPermissions.SupportCreate]);
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now, TestData.TenantId);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Apply(string action = "REPLY") =>
        new ApplyAssociationSupportActionCommandHandler(_w.Store, _w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.TenantId, _request.SupportRequestId, action, new(Guid.NewGuid(), _request.Version, "Reply")), default);

    [Fact, UnitCase("FN-018-03", "UTCID01", "N", Pre = "Open support request at version 0; caller is the association handler", Input = "Reply with the current version and a new reply id",
        Return = "Request IN_PROGRESS, version 1; reply and notice saved once", Exception = "None")]
    public async Task FN018_03_UTCID01_RecordsAuthorizedReplyAndNotice()
    {
        var result = await Apply();

        Assert.Equal((SupportRequestStatus.IN_PROGRESS, 1L), (result.Status, result.Version));
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-03", "UTCID05", "A", Pre = "Caller bound to another tenant/company or not platform admin", Input = "Reply",
        Return = "No message or state write", Exception = "ForbiddenException")]
    public async Task FN018_03_UTCID05_WrongPrincipalCannotChangeConversation()
    {
        _w.Actor.TenantId = Guid.NewGuid();

        await Assert.ThrowsAsync<ForbiddenException>(() => Apply());
        Assert.Empty(_w.Store.Messages);
        Assert.Equal(0, _w.Store.Saves);
    }
}
