using System.Security.Cryptography;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Grpc.Core;
using Xunit;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    [Theory] [InlineData(StatusCode.PermissionDenied)] [InlineData(StatusCode.Unauthenticated)] [InlineData(StatusCode.InvalidArgument)] [InlineData(StatusCode.FailedPrecondition)]
    public async Task Source_rejection_never_retries_rest_or_writes_projection(StatusCode status)
    {
        var path=Path.GetTempFileName();using var rsa=RSA.Create(2048);await File.WriteAllTextAsync(path,rsa.ExportPkcs8PrivateKeyPem());
        try {
            using var wire=new Wire(_=>Task.FromResult(Wire.Rpc(code:status)));using var http=new HttpClient(wire);
            var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["OwnerSync:company-membership-service:BaseUrl"]="https://company.local/",["OwnerSync:company-membership-service:AllowedAuthority"]="company.local",["OwnerSync:Issuer"]="tests",["OwnerSync:KeyId"]="tests",["OwnerSync:PrivateKeyPath"]=path}).Build();
            var source=new OwnerProjectionSync(http,config,null!,TimeProvider.System);var day=new DateTimeOffset(DateTime.UtcNow.Date,TimeSpan.Zero);
            await Assert.ThrowsAsync<InsightsFailure>(()=>source.RunAsync("company-membership-service",Guid.NewGuid(),day,day.AddDays(1),1,default));Assert.Single(wire.Paths);
        } finally {File.Delete(path);}
    }
}
