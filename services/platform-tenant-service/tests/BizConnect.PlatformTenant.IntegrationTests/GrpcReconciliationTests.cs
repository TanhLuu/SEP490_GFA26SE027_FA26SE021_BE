using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.Contracts.Iam.V1;
using BizConnect.PlatformTenant.Application.Integration;
using BizConnect.PlatformTenant.Infrastructure.Identity;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    [Theory]
    [InlineData("PREPARE",false)] [InlineData("ACTIVATE",false)] [InlineData("REVOKE",false)]
    [InlineData("PREPARE",true)] [InlineData("ACTIVATE",true)] [InlineData("REVOKE",true)]
    public async Task Tenant_commands_preserve_action_identity_scope_and_rest_fallback(string action,bool unavailable)
    {
        var path=Path.GetTempFileName();using var rsa=RSA.Create(2048);await File.WriteAllTextAsync(path,rsa.ExportPkcs8PrivateKeyPem());
        try {
            var command=new AssociationAdminAccessCommand(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()) { LifecycleVersion = 42 };
            using var wire=new Wire(async request=>{
                Assert.Equal("Bearer",request.Headers.Authorization!.Scheme);
                if(request.Content!.Headers.ContentType!.MediaType=="application/grpc") {
                    Assert.EndsWith(action switch {"PREPARE"=>"PrepareAssociationAdminAccess","ACTIVATE"=>"ActivateAssociationAdminAccess",_=>"RevokeAssociationAdminAccess"},request.RequestUri!.AbsolutePath);
                    var bytes=await request.Content.ReadAsByteArrayAsync();var body=BizConnect.Contracts.Iam.V1.AssociationAdminAccessRequest.Parser.ParseFrom(bytes[5..]);
                    Assert.Equal(command.CommandId.ToString("D"),body.CommandId);Assert.Equal(command.TenantId.ToString("D"),body.TenantId);Assert.Equal(42,body.LifecycleVersion);
                    return unavailable ? Wire.Rpc(code:StatusCode.Unavailable) : Wire.Rpc(new AssociationAdminAccessResponse{Succeeded=true});
                }
                Assert.Equal("/api/internal/platform-tenant/access",request.RequestUri!.AbsolutePath);
                using var json=JsonDocument.Parse(await request.Content.ReadAsStringAsync());
                Assert.Equal(action,json.RootElement.GetProperty("action").GetString());Assert.Equal(command.CommandId,json.RootElement.GetProperty("commandId").GetGuid());
                Assert.Equal(42,json.RootElement.GetProperty("lifecycleVersion").GetInt64());
                return new HttpResponseMessage(HttpStatusCode.OK){Content=JsonContent.Create(new {state="INACTIVE"})};
            });
            using var http=new HttpClient(wire){Timeout=TimeSpan.FromSeconds(2)};
            var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["PlatformIntegration:IamBaseUrl"]="https://iam.local/",["PlatformServiceCredentials:Issuer"]="tests",["PlatformServiceCredentials:KeyId"]="tests",["PlatformServiceCredentials:PrivateKeyPath"]=path }).Build();
            await new PlatformMachineClient(http,config).ExecuteAsync(command,action,default);
            Assert.Equal(unavailable?2:1,wire.Paths.Count);
        } finally { File.Delete(path); }
    }
    [Theory] [InlineData(StatusCode.Unauthenticated)] [InlineData(StatusCode.PermissionDenied)] [InlineData(StatusCode.InvalidArgument)] [InlineData(StatusCode.FailedPrecondition)]
    public async Task Tenant_rejection_never_downgrades_to_rest(StatusCode rejection)
    {
        var path=Path.GetTempFileName();using var rsa=RSA.Create(2048);await File.WriteAllTextAsync(path,rsa.ExportPkcs8PrivateKeyPem());
        try {
            using var wire=new Wire(_=>Task.FromResult(Wire.Rpc(code:rejection)));using var http=new HttpClient(wire);
            var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> { ["PlatformIntegration:IamBaseUrl"]="https://iam.local/",["PlatformServiceCredentials:Issuer"]="tests",["PlatformServiceCredentials:KeyId"]="tests",["PlatformServiceCredentials:PrivateKeyPath"]=path }).Build();
            await Assert.ThrowsAsync<HttpRequestException>(()=>new PlatformMachineClient(http,config).ExecuteAsync(new(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid()),"REVOKE",default));Assert.Single(wire.Paths);
        } finally { File.Delete(path); }
    }
}
