using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.UploadCompanySupportAttachment;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.UploadCompanySupportAttachment;

/// <summary>
/// Limit pending support images per author.
/// </summary>
[Trait("Scope", "Core")]
public sealed class UploadCompanySupportAttachmentCommandHandlerTests
{
    private readonly SupportRequestsWorld _w = new();
    private readonly SupportRequest _request;
    public UploadCompanySupportAttachmentCommandHandlerTests()
    {
        _w.Actor.IsSuperAdmin = false; _w.Actor.Roles = ["BUSINESS_OWNER"];
        _request = SupportRequestRules.CreateForCompany(TestData.CompanyId, TestData.AccountId, "Question", "Please assist", TestData.Now);
        _w.Store.Requests.Add(_request);
    }

    private Task<SupportAttachmentView> Upload() =>
        new UploadCompanySupportAttachmentCommandHandler(_w.Store, _w.Actor, _w.Clock, _w.Actions()).Handle(new(TestData.CompanyId, _request.SupportRequestId, "../proof.jpg", "image/jpeg", TestData.SupportImage), default);

    [Fact]
    public async Task LimitsPendingImagesPerAuthor()
    {
        for (var i = 0; i < 6; i++)
            await _w.Store.SeedFile(_w.Files, _request.SupportRequestId, TestData.AccountId, attached: false);

        await Assert.ThrowsAsync<ApplicationValidationException>(() => Upload());
        Assert.Equal(6, _w.Files.Puts);
        Assert.Equal(6, _w.Store.Attachments.Count);
        Assert.Equal(0, _w.Store.Saves);
    }
}
