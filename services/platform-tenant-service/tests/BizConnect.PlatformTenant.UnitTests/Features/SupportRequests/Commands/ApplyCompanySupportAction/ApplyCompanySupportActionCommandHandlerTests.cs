using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.ApplyCompanySupportAction;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.ApplyCompanySupportAction;

public sealed class ApplyCompanySupportActionCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public ApplyCompanySupportActionCommandHandlerTests()
    {
        _w.Actor.IsSuperAdmin = false; _w.Actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportRequestResponse> Apply(string action = "REPLY") =>
        new ApplyCompanySupportActionCommandHandler(_w.Store, _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.CompanyId, _request.SupportRequestId, action, new(Guid.NewGuid(), _request.Version, "Reply")), default);

    [Fact]
    public async Task RecordsAuthorizedReplyAndNotice()
    {
        var result = await Apply();

        Assert.Equal((SupportRequestStatus.OPEN, 1L), (result.Status, result.Version));
        Assert.Equal("Reply", Assert.Single(_w.Store.Messages).Body);
        Assert.Single(_w.Store.Notices);
        Assert.Equal(1, _w.Store.Saves);
    }

    [Fact]
    public async Task RequesterWaitsForReceiverTurn()
    {
        _w.Store.Messages.Add(SupportRules.Activity(_request, TestData.AccountId, "BUSINESS", "CREATED", "Doanh nghiệp đã gửi yêu cầu hỗ trợ.", TestData.Now).Message);

        await Assert.ThrowsAsync<ConflictException>(() => Apply());
        Assert.Single(_w.Store.Messages);
        Assert.Equal(0, _w.Store.Saves);
    }

    [Fact]
    public async Task RequesterCannotResolveOwnRequest()
    {
        await Assert.ThrowsAsync<ApplicationValidationException>(() => Apply("RESOLVE"));
        Assert.Empty(_w.Store.Messages);
        Assert.Equal(0, _w.Store.Saves);
    }
}
