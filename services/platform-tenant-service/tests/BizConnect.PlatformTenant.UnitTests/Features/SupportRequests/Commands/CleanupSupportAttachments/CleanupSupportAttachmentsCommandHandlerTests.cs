using BizConnect.PlatformTenant.UnitTests.Common;
using Xunit;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Application.Features.SupportRequests.Commands.CleanupSupportAttachments;

namespace BizConnect.PlatformTenant.UnitTests.Features.SupportRequests.Commands.CleanupSupportAttachments;

public sealed class CleanupSupportAttachmentsCommandHandlerTests
{
    private readonly FakeSupportStore _store = new();
    private readonly FakePrivateFiles _files = new();
    private readonly SupportRequest _request;
    public CleanupSupportAttachmentsCommandHandlerTests()
    {
        
        _request = SupportRequestRules.Create(TestData.TenantId, Guid.NewGuid(), "Question", "Please assist", TestData.Now);
        _store.Requests.Add(_request);
    }

    [Fact]
    public async Task RemovesOnlyExpiredUnsentImages()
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
