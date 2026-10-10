using System.Security.Cryptography;
using System.Net;
using System.Net.Http.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using BizConnect.Contracts.Platform.V1;
using Microsoft.Extensions.Configuration;
using Grpc.Core;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    [Theory] [InlineData(HttpStatusCode.OK)] [InlineData(HttpStatusCode.Forbidden)] [InlineData(HttpStatusCode.Unauthorized)] [InlineData(HttpStatusCode.BadRequest)] [InlineData(HttpStatusCode.Conflict)]
    public async Task Referral_uses_group_policy_and_preserves_terminal_rejection(HttpStatusCode status)
    {
        var tenant=Guid.NewGuid();using var rsa=RSA.Create(2048);
        using var wire=new Wire(request=> {
            Assert.Equal($"/api/internal/package-capabilities/tenants/{tenant:D}/B2B_NETWORKING", request.RequestUri!.AbsolutePath);
            var at=DateTimeOffset.UtcNow;
            return Task.FromResult(new HttpResponseMessage(status) { Content=JsonContent.Create(new {tenantId=tenant,code="B2B_NETWORKING",isEnabled=true,evaluatedAt=at,validUntil=at.AddSeconds(10)}) });
        });
        using var http=new HttpClient(wire){Timeout=TimeSpan.FromSeconds(2)};
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["B2BAuthorities:platform-tenant-service:BaseUrl"]="https://platform.local/",["B2BAuthorities:platform-tenant-service:AllowedAuthority"]="platform.local",["B2BServiceAuthentication:Issuer"]="tests",["B2BServiceAuthentication:KeyId"]="tests",["B2BServiceAuthentication:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem()}).Build();
        var gate=new MemberReferralFeatureGate(new PrivateAuthorityClient(http,config));
        if(status==HttpStatusCode.OK)await gate.RequireEnabledAsync(tenant,Guid.NewGuid(),default);else await Assert.ThrowsAsync<RequestFailure>(()=>gate.RequireEnabledAsync(tenant,Guid.NewGuid(),default));
        Assert.Single(wire.Paths);
    }
}
