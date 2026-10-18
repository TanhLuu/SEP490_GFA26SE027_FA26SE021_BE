using BizConnect.Gateway.Security;
using Xunit;

namespace BizConnect.Gateway.Tests;

public sealed class PrivateMessageUploadPolicyTests
{
    private const string Path = "/b2b-networking/api/companies/11111111-1111-4111-8111-111111111111/b2b/conversations/22222222-2222-4222-8222-222222222222/messages/files";

    [Fact]
    public void LargerBodyLimitAppliesOnlyToPrivateMessageMultipartPost()
    {
        Assert.True(PrivateMessageUploadPolicy.IsUpload(Path, "POST"));
        Assert.False(PrivateMessageUploadPolicy.IsUpload(Path, "GET"));
        Assert.False(PrivateMessageUploadPolicy.IsUpload(Path.Replace("b2b-networking", "company-membership"), "POST"));
        Assert.False(PrivateMessageUploadPolicy.IsUpload(Path.Replace("conversations", "unknown"), "POST"));
        Assert.False(PrivateMessageUploadPolicy.IsUpload(Path.Replace("22222222-2222-4222-8222-222222222222", "unknown"), "POST"));
        Assert.False(PrivateMessageUploadPolicy.IsUpload(Path + "/unknown", "POST"));
    }
}
