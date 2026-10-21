using System.Net;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class LiveIntegrationBoundaryTests
{
    [Fact]
    public async Task RealRsaVerifierLiveAuthorityAndRevocationIgnoreTokenAndHeaderSpoofing()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(host.Categories)).StatusCode);
        foreach (var kind in new[] { "HS256", "key", "issuer" })
        {
            using var untrusted = host.CreateClient();
            var calls = host.Iam.Calls;
            untrusted.DefaultRequestHeaders.Authorization = new("Bearer", host.Iam.Token([new("sub", host.Account.ToString())],
                issuer: kind == "issuer" ? "wrong" : "content-tests", wrongKey: kind == "key", hmac: kind == "HS256"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await untrusted.GetAsync("/api/system/info")).StatusCode);
            Assert.Equal(calls, host.Iam.Calls);
        }

        using var staff = host.Client("CUSTOM", scope: "TENANT", permission: true);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(host.Categories)).StatusCode);
        using var noPermission = host.Client("CUSTOM", scope: "TENANT");
        noPermission.DefaultRequestHeaders.Add("X-Role", "ASSOCIATION_ADMIN");
        noPermission.DefaultRequestHeaders.Add("X-Tenant-Id", host.Tenant.ToString());
        noPermission.DefaultRequestHeaders.Add("X-Permissions", "COMMUNITY_CONTENT_READ");
        noPermission.DefaultRequestHeaders.Authorization = new("Bearer", host.Iam.Token(
            [new("sub", host.Account.ToString()), new("role", "CUSTOM"), new("scope_type", "TENANT"), new("tenant_id", host.Tenant.ToString())],
            injected: [new("role", "ASSOCIATION_ADMIN"), new("permission", "COMMUNITY_CONTENT_READ"), new("tenant_id", host.Tenant.ToString())]));
        Assert.Equal(HttpStatusCode.Forbidden, (await noPermission.GetAsync(host.Categories)).StatusCode);
        host.Iam.RemoveAdminPermission = true;
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(host.Categories)).StatusCode);
        host.Iam.RemoveAdminPermission = false;
        host.Iam.Revoked = true;
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync(host.Categories)).StatusCode);
        host.Iam.Revoked = false; host.Iam.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.GetAsync(host.Categories)).StatusCode);
    }

}
