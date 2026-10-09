using System.Security.Cryptography;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.Contracts.Platform.V1;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.FileProviders;
using Grpc.Core;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    private sealed class Actor(Guid tenant):ICurrentActor { public bool IsAuthenticated=>true;public Guid? AccountId=>Guid.NewGuid();public string? Role=>"ASSOCIATION_ADMIN";public IReadOnlySet<string> Permissions=>new HashSet<string>();public Guid? TenantId=>tenant;public Guid? UnitId=>null;public Guid? CompanyId=>null;public string? Scope=>"TENANT"; }
    private sealed class Environment:IHostEnvironment {public string EnvironmentName{get;set;}="Development";public string ApplicationName{get;set;}="test";public string ContentRootPath{get;set;}=".";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();}
    [Theory] [InlineData(StatusCode.OK)] [InlineData(StatusCode.PermissionDenied)] [InlineData(StatusCode.Unauthenticated)] [InlineData(StatusCode.InvalidArgument)] [InlineData(StatusCode.FailedPrecondition)]
    public async Task Voting_rpc_preserves_capability_scope_and_terminal_rejection(StatusCode status)
    {
        var tenant=Guid.NewGuid();using var rsa=RSA.Create(2048);
        using var wire=new Wire(_=>Task.FromResult(Wire.Rpc(new CapabilityResponse {TenantId=tenant.ToString("D"),CapabilityCode="VOTING",IsEnabled=true,EvaluatedAt=DateTimeOffset.UtcNow.ToString("O")},status)));
        using var http=new HttpClient(wire){Timeout=TimeSpan.FromSeconds(2)};
        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["PlatformCapabilities:BaseUrl"]="https://platform.local/",["PlatformCapabilities:AllowedAuthority"]="platform.local",["CommunityLookupServiceAuthentication:Issuer"]="tests",["CommunityLookupServiceAuthentication:KeyId"]="tests",["CommunityLookupServiceAuthentication:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem()}).Build();
        var accessor=new HttpContextAccessor{HttpContext=new DefaultHttpContext()};
        var client=new PlatformVotingClient(new CommunityPrivateClient(http,accessor,config,new Environment(),new Actor(tenant),TimeProvider.System),accessor);
        if(status==StatusCode.OK)Assert.True(await client.IsEnabledAsync(tenant,default));else await Assert.ThrowsAsync<ExternalDependencyUnavailableException>(()=>client.IsEnabledAsync(tenant,default));
        Assert.Single(wire.Paths);
    }
}
