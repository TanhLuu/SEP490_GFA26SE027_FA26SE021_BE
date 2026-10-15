using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using BizConnect.Contracts.Insights.V1;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Reconciliation;

public sealed class AuditIpTransportTests
{
    public class EvidenceStore : DispatchProxy
    {
        public OwnerEvidence? Received;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IReportingStore.IngestAsync), method!.Name);
            Received = Assert.IsType<OwnerEvidence>(args![0]);
            return Task.FromResult(true);
        }
    }

    [Theory]
    [InlineData(false, "203.0.113.8")]
    [InlineData(true, "2001:db8::42")]
    [InlineData(false, null)]
    [InlineData(true, null)]
    public async Task SyncPreservesOriginatingIpAcrossGrpcAndRestWithoutInventingLegacyIp(bool fallback, string? ip)
    {
        var path = Path.GetTempFileName();
        using var rsa = RSA.Create(2048);
        await File.WriteAllTextAsync(path, rsa.ExportPkcs8PrivateKeyPem());
        try
        {
            var evidence = new OwnerEvidence(Guid.NewGuid(), "platform-tenant-service",
                "platform-tenant-service.tenant-history.v1", 1, Guid.NewGuid(), "ADMIN", "Tenant_CLOSED",
                "Tenant", Guid.NewGuid(), "SUCCESS", Guid.NewGuid(), null, DateTimeOffset.UtcNow, ip);
            using var wire = new Wire(request =>
            {
                Assert.NotNull(request.Headers.Authorization);
                if (request.RequestUri!.AbsolutePath.EndsWith("/GetEvidencePage", StringComparison.Ordinal))
                    return Task.FromResult(fallback ? Wire.Rpc(code: StatusCode.Unavailable)
                        : Wire.Rpc(new GetEvidencePageResponse
                        {
                            Items = { new OwnerEvidenceItem
                            {
                                EventId = evidence.EventId.ToString(), Producer = evidence.Producer,
                                EventType = evidence.EventType, PayloadVersion = 1,
                                TenantId = evidence.TenantId.ToString(), Category = evidence.Category,
                                Action = evidence.Action, ResourceType = evidence.ResourceType,
                                ResourceId = evidence.ResourceId.ToString(), Result = evidence.Result,
                                ActorId = evidence.ActorId.ToString(), OccurredAt = evidence.OccurredAt.ToString("O"),
                                IpAddress = ip ?? string.Empty
                            } }
                        }));
                Assert.True(fallback);
                Assert.Equal("/api/internal/insights/evidence", request.RequestUri.AbsolutePath);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                { Content = JsonContent.Create(new EvidencePage([evidence], null)) });
            });
            using var http = new HttpClient(wire);
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OwnerSync:platform-tenant-service:BaseUrl"] = "https://platform.local/",
                ["OwnerSync:platform-tenant-service:AllowedAuthority"] = "platform.local",
                ["OwnerSync:Issuer"] = "tests", ["OwnerSync:KeyId"] = "tests", ["OwnerSync:PrivateKeyPath"] = path
            }).Build();
            var store = DispatchProxy.Create<IReportingStore, EvidenceStore>();
            await new OwnerProjectionSync(http, config, store, TimeProvider.System)
                .SyncEvidenceAsync("platform-tenant-service", null, 1, default);
            Assert.Equal(evidence, ((EvidenceStore)(object)store).Received);
            Assert.Equal(fallback ? 2 : 1, wire.Paths.Count);
        }
        finally { File.Delete(path); }
    }
}
