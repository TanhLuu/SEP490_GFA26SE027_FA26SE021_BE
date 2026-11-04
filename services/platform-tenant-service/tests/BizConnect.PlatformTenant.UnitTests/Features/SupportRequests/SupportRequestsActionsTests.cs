using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantAccess;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplySupportConversationAction;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests;

// FN-018-02 View requests and start handling
// FN-018-04 Resolve a request
// FN-018-05 Reopen and track submitted requests
public sealed class SupportRequestsActionsTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public SupportRequestsActionsTests()
    {
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Reply(SupportReplyInput input, string action = "REPLY", Guid? tenant = null) =>
        new ApplySupportConversationActionCommandHandler(_w.Access(), _w.Actor, _w.Clock, _w.Actions()).Handle(new(tenant, _request.SupportRequestId, action, input), default);

    [Fact, UnitCase("FN-018-02", "UTCID04", "A", Pre = "Valid stored state", Input = "Wrong expected version",
        Return = "Request untouched", Exception = "ConflictException")]
    public async Task FN018_02_UTCID04_StaleVersionIsRejectedBeforeMutation()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Reply(new(Guid.NewGuid(), 99, "Reply")));
        Assert.Equal(0, _request.Version);
        Assert.Empty(_w.Store.Messages);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-04", "UTCID02", "N", Pre = "Receiver already started handling", Input = "Resolution with current version",
        Return = "Resolution, message and notice saved", Exception = "None")]
    public async Task FN018_04_UTCID02_ReceiverResolvesInProgressRequest()
    {
        _request.Reply(true);

        var result = await Reply(new(Guid.NewGuid(), 0, "Solved"), "RESOLVE");

        Assert.Equal((SupportRequestStatus.RESOLVED, "Solved", _w.Clock.Now), (result.Status, result.ResolutionText, result.ResolvedAt));
        Assert.Equal(SupportMessageKind.RESOLVE, Assert.Single(_w.Store.Messages).Kind);
    }

    [Fact, UnitCase("FN-018-05", "UTCID02", "N", Pre = "Request is resolved and caller is requester association", Input = "Reopen with current version",
        Return = "Resolution cleared; one reopen activity", Exception = "None")]
    public async Task FN018_05_UTCID02_RequesterReopensResolvedRequest()
    {
        _request.Reply(true);
        _request.Resolve(TestData.Now, "Earlier resolution");
        _w.Actor.IsSuperAdmin = false;
        _w.Actor.Roles = ["ASSOCIATION_ADMIN"];
        _w.Actor.Granted.UnionWith([TenantPermissions.SupportRead, TenantPermissions.SupportCreate]);

        var result = await Reply(new(Guid.NewGuid(), 0, "Need help again"), "REOPEN", TestData.TenantId);

        Assert.Equal(SupportRequestStatus.IN_PROGRESS, result.Status);
        Assert.Null(result.ResolvedAt);
        Assert.Null(result.ResolutionText);
        Assert.Equal(SupportMessageKind.REOPEN, Assert.Single(_w.Store.Messages).Kind);
    }

    [Fact, UnitCase("FN-018-04", "UTCID03", "A", Pre = "Request still OPEN (no reply yet)", Input = "Resolution with current version", Return = "Not resolved; nothing saved", Exception = "ConflictException")]
    public async Task FN018_04_UTCID03_RequestMustBeHandledBeforeResolving()
    {
        await Assert.ThrowsAsync<ConflictException>(() => Reply(new(Guid.NewGuid(), 0, "Solved"), "RESOLVE"));
        Assert.Equal(SupportRequestStatus.OPEN, _request.Status);
        Assert.Empty(_w.Store.Messages);
    }

    [Fact, UnitCase("FN-018-04", "UTCID04", "A", Pre = "Caller is not a Super Admin", Input = "Resolution in the platform workspace", Return = "Not resolved", Exception = "ForbiddenException")]
    public async Task FN018_04_UTCID04_OnlySuperAdminResolvesPlatformRequests()
    {
        _request.Reply(true);
        _w.Actor.IsSuperAdmin = false;

        await Assert.ThrowsAsync<ForbiddenException>(() => Reply(new(Guid.NewGuid(), 0, "Solved"), "RESOLVE"));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, _request.Status);
    }

    [Fact, UnitCase("FN-018-04", "UTCID05", "B", Pre = "Request IN_PROGRESS", Input = "Resolution text of 8001 characters (max 8000)", Return = "Not resolved", Exception = "ApplicationValidationException")]
    public async Task FN018_04_UTCID05_ResolutionOver8000IsRejected()
    {
        _request.Reply(true);

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Reply(new(Guid.NewGuid(), 0, new string('r', 8001)), "RESOLVE"));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, _request.Status);
    }

    [Fact, UnitCase("FN-018-04", "UTCID06", "A", Pre = "Request IN_PROGRESS at version 0", Input = "Resolution with version 5 (stale)", Return = "Not resolved", Exception = "ConflictException")]
    public async Task FN018_04_UTCID06_StaleResolutionIsRejected()
    {
        _request.Reply(true);

        await Assert.ThrowsAsync<ConflictException>(() => Reply(new(Guid.NewGuid(), 5, "Solved"), "RESOLVE"));
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, _request.Status);
    }
}
