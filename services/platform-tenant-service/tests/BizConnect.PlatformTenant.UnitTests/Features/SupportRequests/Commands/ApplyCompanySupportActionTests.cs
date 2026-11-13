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
// FN-018-03 Exchange and add photos; FN-018-04 Resolve request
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

    [Fact, UnitCase("FN-018-03", "UTCID02", "N", Pre = "Own company support request at version 0", Input = "Business replies with the current version and a new reply id",
        Return = "Request stays OPEN, version 1; reply and notice saved once", Exception = "None")]
    public async Task FN018_03_UTCID02_RecordsAuthorizedReplyAndNotice()
    {
        var result = await Apply();

        Assert.Equal((SupportRequestStatus.OPEN, 1L), (result.Status, result.Version));
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-03", "UTCID09", "A", Pre = "Business sent the request; the receiver has not answered yet", Input = "Business replies again",
        Return = "Reply refused; nothing saved", Exception = "ConflictException")]
    public async Task FN018_03_UTCID09_RequesterWaitsForReceiverTurn()
    {
        _w.Store.Messages.Add(SupportRules.Activity(_request, TestData.AccountId, "BUSINESS", "CREATED", "Doanh nghiệp đã gửi yêu cầu hỗ trợ.", TestData.Now).Message);

        await Assert.ThrowsAsync<ConflictException>(() => Apply());
        Assert.Single(_w.Store.Messages);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact, UnitCase("FN-018-04", "UTCID02", "A", Pre = "Business is the requester", Input = "Business tries to RESOLVE its own request",
        Return = "No transition; nothing saved", Exception = "ApplicationValidationException")]
    public async Task FN018_04_UTCID02_RequesterCannotResolveOwnRequest()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Apply("RESOLVE"));
        Assert.Empty(_w.Store.Messages);
        Assert.Equal(0, _w.Store.Saves);
    }
}
