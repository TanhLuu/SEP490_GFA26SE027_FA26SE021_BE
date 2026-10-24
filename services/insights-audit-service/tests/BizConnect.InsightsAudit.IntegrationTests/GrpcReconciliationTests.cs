using System.Security.Cryptography;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Grpc.Core;
using Xunit;
using BizConnect.Contracts.Insights.V1;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
namespace Reconciliation;
public sealed class GrpcReconciliationTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public async Task AuditRefreshCoalescesConcurrentReadsAndPreservesLastSuccessOnSourceRejection()
    {
        var path = Path.GetTempFileName(); using var rsa = RSA.Create(2048);
        await File.WriteAllTextAsync(path, rsa.ExportPkcs8PrivateKeyPem());
        try
        {
            var rejected = false;
            var clock = new Clock();
            using var wire = new Wire(request => {
                Assert.EndsWith("/GetEvidencePage", request.RequestUri!.AbsolutePath);
                Assert.NotNull(request.Headers.Authorization);
                clock.Now = clock.Now.AddSeconds(6); // A slow scan must coalesce from completion, not its start.
                return Task.FromResult(rejected ? Wire.Rpc(code: StatusCode.PermissionDenied)
                    : Wire.Rpc(new GetEvidencePageResponse()));
            });
            using var http = new HttpClient(wire);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?> {
                ["OwnerSync:platform-tenant-service:BaseUrl"] = "https://platform.local/",
                ["OwnerSync:platform-tenant-service:AllowedAuthority"] = "platform.local",
                ["OwnerSync:iam-service:BaseUrl"] = "https://iam.local/",
                ["OwnerSync:iam-service:AllowedAuthority"] = "iam.local",
                ["OwnerSync:Issuer"] = "tests", ["OwnerSync:KeyId"] = "tests", ["OwnerSync:PrivateKeyPath"] = path,
            }).Build();
            using var provider = new ServiceCollection().AddScoped(_ => new OwnerProjectionSync(http, config, null!, clock)).BuildServiceProvider();
            using var refresh = new AuditRefresh(provider.GetRequiredService<IServiceScopeFactory>(), config, clock, NullLogger<AuditRefresh>.Instance);
            var results = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => refresh.RefreshAsync(null, default)));
            Assert.All(results, result => { Assert.Equal("UPDATED", result.Status); Assert.Equal(clock.Now, result.LastSynchronizedAt); });
            Assert.Equal(2, wire.Paths.Count); // IAM and Platform evidence; no metric scan or REST retry.
            var lastSuccess = clock.Now;
            clock.Now = clock.Now.AddSeconds(6); rejected = true;
            var failure = await refresh.RefreshAsync(null, default);
            Assert.Equal("UNAVAILABLE", failure.Status); Assert.Equal(lastSuccess, failure.LastSynchronizedAt);
            Assert.Equal(4, wire.Paths.Count);
            Assert.Equal(failure, await refresh.RefreshAsync(null, default));
            Assert.Equal(4, wire.Paths.Count); // Failed reads coalesce too.
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public async Task UnconfiguredPlatformRefreshDoesNotResolveOwnerClientOrInventFreshness()
    {
        using var provider = new ServiceCollection().BuildServiceProvider();
        using var refresh = new AuditRefresh(provider.GetRequiredService<IServiceScopeFactory>(),
            new ConfigurationBuilder().Build(), TimeProvider.System, NullLogger<AuditRefresh>.Instance);
        var result = await refresh.RefreshAsync(null, default);
        Assert.Equal("NOT_CONFIGURED", result.Status); Assert.Null(result.LastSynchronizedAt);
    }

    [Theory] [InlineData(StatusCode.PermissionDenied)] [InlineData(StatusCode.Unauthenticated)] [InlineData(StatusCode.InvalidArgument)] [InlineData(StatusCode.FailedPrecondition)]
    public async Task Source_rejection_never_retries_rest_or_writes_projection(StatusCode status)
    {
        var path=Path.GetTempFileName();using var rsa=RSA.Create(2048);await File.WriteAllTextAsync(path,rsa.ExportPkcs8PrivateKeyPem());
        try {
            using var wire=new Wire(_=>Task.FromResult(Wire.Rpc(code:status)));using var http=new HttpClient(wire);
            var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["OwnerSync:company-membership-service:BaseUrl"]="https://company.local/",["OwnerSync:company-membership-service:AllowedAuthority"]="company.local",["OwnerSync:Issuer"]="tests",["OwnerSync:KeyId"]="tests",["OwnerSync:PrivateKeyPath"]=path}).Build();
            var source=new OwnerProjectionSync(http,config,null!,TimeProvider.System);var day=BizConnect.Time.VietnamTime.DayStart(DateTimeOffset.UtcNow);
            await Assert.ThrowsAsync<InsightsFailure>(()=>source.RunAsync("company-membership-service",Guid.NewGuid(),day,day.AddDays(1),1,default));Assert.Single(wire.Paths);
        } finally {File.Delete(path);}
    }
}
