using System.Security.Cryptography;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Infrastructure.Integration;
using BizConnect.Contracts.Platform.V1;
using Microsoft.Extensions.Configuration;
using Grpc.Core;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    [Theory] [InlineData(StatusCode.OK)] [InlineData(StatusCode.PermissionDenied)] [InlineData(StatusCode.Unauthenticated)] [InlineData(StatusCode.InvalidArgument)] [InlineData(StatusCode.FailedPrecondition)]
    public async Task Referral_rpc_preserves_tenant_capability_and_terminal_rejection(StatusCode status)
    {
        var tenant=Guid.NewGuid();using var rsa=RSA.Create(2048);
        using var wire=new Wire(_=>Task.FromResult(Wire.Rpc(new CapabilityResponse {TenantId=tenant.ToString("D"),CapabilityCode="MEMBER_REFERRAL",IsEnabled=true,EvaluatedAt=DateTimeOffset.UtcNow.ToString("O")},status)));
        using var http=new HttpClient(wire){Timeout=TimeSpan.FromSeconds(2)};
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["B2BAuthorities:platform-tenant-service:BaseUrl"]="https://platform.local/",["B2BAuthorities:platform-tenant-service:AllowedAuthority"]="platform.local",["B2BServiceAuthentication:Issuer"]="tests",["B2BServiceAuthentication:KeyId"]="tests",["B2BServiceAuthentication:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem()}).Build();
        var gate=new MemberReferralFeatureGate(new PrivateAuthorityClient(http,config));
        if(status==StatusCode.OK)await gate.RequireEnabledAsync(tenant,Guid.NewGuid(),default);else await Assert.ThrowsAsync<RequestFailure>(()=>gate.RequireEnabledAsync(tenant,Guid.NewGuid(),default));
        Assert.Single(wire.Paths);
    }
}
