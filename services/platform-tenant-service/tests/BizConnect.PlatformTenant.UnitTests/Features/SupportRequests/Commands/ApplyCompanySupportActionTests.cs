using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyCompanySupportAction;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-03 Exchange messages and add photos
// FN-018-04 Resolve a request
public sealed class ApplyCompanySupportActionTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public ApplyCompanySupportActionTests()
    {
        _w.Actor.IsSuperAdmin = false; _w.Actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Apply(string action = "REPLY") =>
        new ApplyCompanySupportActionCommandHandler(_w.Store, _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.CompanyId, _request.SupportRequestId, action, new(Guid.NewGuid(), _request.Version, "Reply")), default);

    [Fact, UnitCase("FN-018-03", "UTCID03", "N", Pre = "Valid stored state", Input = "Current version and unique reply identity",
        Return = "Reply, notice and version saved once", Exception = "None")]
    public async Task FN018_03_UTCID03_RecordsAuthorizedReplyAndNotice()
    {
        var result = await Apply();

        Assert.Equal((SupportRequestStatus.OPEN, 1L), (result.Status, result.Version));
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-04", "UTCID01", "A", Pre = "Valid stored state", Input = "Business requester attempts RESOLVE",
        Return = "No unauthorized transition", Exception = "ApplicationValidationException")]
    public async Task FN018_04_UTCID01_RequesterCannotResolveOwnRequest()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Apply("RESOLVE"));
        Assert.Empty(_w.Store.Messages);
        Assert.Equal(0, _w.Store.Saves);
    }
}
