using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadCompanySupportAttachment;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-03 Exchange messages and add photos
public sealed class UploadCompanySupportAttachmentTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public UploadCompanySupportAttachmentTests()
    {
        _w.Actor.IsSuperAdmin = false; _w.Actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportAttachmentView> Upload() =>
        new UploadCompanySupportAttachmentCommandHandler(_w.Store, _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.CompanyId, _request.SupportRequestId, "../proof.jpg", "image/jpeg", TestData.SupportImage), default);

    [Fact, UnitCase("FN-018-03", "UTCID06", "B", Pre = "Author already has six pending images", Input = "Seventh image",
        Return = "No additional object", Exception = "ApplicationValidationException")]
    public async Task FN018_03_UTCID06_LimitsPendingImagesPerAuthor()
    {
        for (var i = 0; i < 6; i++)
            await _w.Store.SeedFile(_w.Files, _request.SupportRequestId, TestData.AccountId, attached: false);

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Upload());
        Assert.Equal(6, _w.Files.Puts);
        Assert.Equal(6, _w.Store.Attachments.Count);
        Assert.Equal(0, _w.Store.Saves);
    }
}
