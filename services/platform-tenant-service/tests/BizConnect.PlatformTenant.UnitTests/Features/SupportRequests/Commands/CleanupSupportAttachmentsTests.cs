using BizConnect.PlatformTenant.UnitTests.Common;
using BizConnect.Testing;
using Xunit;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CleanupSupportAttachments;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands;

// FN-018-03 Exchange messages and add photos
public sealed class CleanupSupportAttachmentsTests
{
    private readonly FakeSupportStore _store = new();
    private readonly FakePrivateFiles _files = new();
    private readonly SupportRequest _request;
    public CleanupSupportAttachmentsTests()
    {
        
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _store.Requests.Add(_request);
    }

    [Fact, UnitCase("FN-018-03", "UTCID05", "N", Pre = "One expired pending, one attached and one fresh image", Input = "Cleanup tick",
        Return = "Only expired pending object and metadata removed", Exception = "None")]
    public async Task FN018_03_UTCID05_RemovesOnlyExpiredUnsentImages()
    {
        var expired = await _store.SeedFile(_files, _request.SupportRequestId, TestData.AccountId, attached: false, created: TestData.Now.AddDays(-2));
        var attached = await _store.SeedFile(_files, _request.SupportRequestId, TestData.AccountId, created: TestData.Now.AddDays(-2));
        var fresh = await _store.SeedFile(_files, _request.SupportRequestId, TestData.AccountId, attached: false);
        var result = await new CleanupSupportAttachmentsCommandHandler(_store, _store, _files).Handle(new(TestData.Now), default);

        Assert.Equal(1, result);
        Assert.Same(expired, Assert.Single(_store.Removed));
        Assert.Contains(attached, _store.Attachments);
        Assert.Contains(fresh, _store.Attachments);
        Assert.Equal(expired.ObjectKey, Assert.Single(_files.Deleted));
    }
}
