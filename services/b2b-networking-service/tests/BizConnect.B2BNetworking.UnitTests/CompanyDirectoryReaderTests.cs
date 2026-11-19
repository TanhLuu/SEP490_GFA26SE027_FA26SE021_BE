using System.Net;
using System.Security.Cryptography;
using BizConnect.B2BNetworking.Infrastructure.External;
using BizConnect.Contracts.Company.V1;
using Google.Protobuf;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BizConnect.B2BNetworking.UnitTests;

public sealed class CompanyDirectoryReaderTests
{
    private sealed class Lifetime : IHostApplicationLifetime
    {
        public CancellationToken ApplicationStarted => default;
        public CancellationToken ApplicationStopping => default;
        public CancellationToken ApplicationStopped => default;
        public void StopApplication() { }
    }

    private sealed class Source : HttpMessageHandler
    {
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public int Calls;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            Started.TrySetResult();
            await Release.Task.WaitAsync(ct);
            var page = new B2BCompanyPageResponse();
            page.Snapshots.Add(new B2BCompanySnapshotResponse { CompanyId = Guid.NewGuid().ToString(), DisplayName = "Fixture", Status = "ACTIVE", UpdatedAt = DateTimeOffset.UtcNow.ToString("O"), SourceVersion = 1 });
            var body = page.ToByteArray();
            var framed = new byte[body.Length + 5];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(framed.AsSpan(1, 4), body.Length);
            body.CopyTo(framed, 5);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Version = HttpVersion.Version20, Content = new ByteArrayContent(framed) };
            response.Content.Headers.ContentType = new("application/grpc");
            response.TrailingHeaders.Add("grpc-status", "0");
            return response;
        }
    }

    [Fact]
    public async Task ConcurrentReadsShareSourceOnlyWhileRunningAndCallerCancellationIsIndependent()
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["B2BAuthorities:company-membership-service:BaseUrl"] = "https://fixture.invalid/",
            ["B2BAuthorities:company-membership-service:AllowedAuthority"] = "fixture.invalid",
            ["B2BServiceAuthentication:Issuer"] = "fixture",
            ["B2BServiceAuthentication:KeyId"] = "fixture",
            ["B2BServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        using var source = new Source();
        using var http = new HttpClient(source);
        await using var services = new ServiceCollection().AddScoped(_ => new PrivateAuthorityClient(http, config)).BuildServiceProvider();
        var reader = new CompanyDirectoryReader(services.GetRequiredService<IServiceScopeFactory>(), config, new Lifetime(), NullLogger<CompanyDirectoryReader>.Instance);
        using var cancellation = new CancellationTokenSource();
        var first = reader.ReadAsync(cancellation.Token);
        await source.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = reader.ReadAsync(default);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);
        source.Release.SetResult();
        Assert.Single(await second);
        Assert.Equal(1, source.Calls);
        Assert.Single(await reader.ReadAsync(default));
        Assert.Equal(2, source.Calls);
    }
}
