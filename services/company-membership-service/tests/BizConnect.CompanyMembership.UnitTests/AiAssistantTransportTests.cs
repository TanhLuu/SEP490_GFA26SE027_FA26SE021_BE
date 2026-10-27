using BizConnect.CompanyMembership.Domain.Enums;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AiAssistantTransportTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task NoEvidenceAcceptsDurableAndLegacyIds_ButStillRejectsInvalidPayloads(bool streaming, bool durable)
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["AiAssistant:SourceTypes:0"] = "ASSOCIATION_DOCUMENT", ["AiAssistant:AssociationDocumentSourceType"] = "ASSOCIATION_DOCUMENT", ["AiAssistant:TopK"] = "5",
            ["AiContext:BaseUrl"] = "http://localhost:5901/", ["AiContext:AllowedAuthority"] = "localhost:5901", ["AiContext:AllowLocalHttp"] = "true",
            ["AiServiceAuthentication:Issuer"] = "https://issuer.test", ["AiServiceAuthentication:Audience"] = "ai-service",
            ["AiServiceAuthentication:KeyId"] = "test-company", ["AiServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        var store = new MembershipBenefitTests.Store();
        store.Rows.Add(new AssociationAiPolicy { ScopeKey = "PLATFORM", Disclaimer = "Policy", NoEvidenceMessage = "No evidence" });
        var tenant = Guid.NewGuid(); var document = Guid.NewGuid();
        store.Rows.Add(new AssociationKnowledgeDocument { TenantId = tenant, DocumentId = document, Status = KnowledgeDocumentStatus.ACTIVE });
        var transport = new Transport();
        using var client = new AiAssistantClient(new HttpClient(transport), config, new Environment(), TimeProvider.System, store);
        Guid? identity = durable ? Guid.NewGuid() : null;
        object citation = new { source_type = "ASSOCIATION_DOCUMENT", external_source_id = tenant.ToString("D"),
            external_document_id = document.ToString("D"), excerpt = "Approved", score = 1.0, source_version = "1" };
        void Body(Guid? id, string status = "SUCCEEDED", int count = 0, object[]? citations = null, bool noEvidence = true)
        {
            var json = JsonSerializer.Serialize(new { execution_id = id, status, content = "No evidence", no_evidence = noEvidence,
                retrieved_chunk_count = count, citations = citations ?? [], duplicate = true });
            transport.Media = streaming ? "text/event-stream" : "application/json";
            transport.Body = streaming ? "event: done\ndata: " + json + "\n\n" : json;
        }
        Task<object> Send() => client.SendAsync(AiAssistantOperation.Answer, tenant, Guid.NewGuid(), Guid.NewGuid(),
            new("Question", Guid.NewGuid()), default, streaming ? (_, _) => Task.CompletedTask : null);
        Body(identity);
        var answer = Assert.IsType<AiAnswerView>(await Send());
        Assert.True(answer.NoEvidence); Assert.True(answer.Duplicate); Assert.Equal(identity, answer.ExecutionId);
        foreach (var invalid in new Action[] {
            () => Body(Guid.Empty), () => Body(identity, status: "FAILED"), () => Body(identity, count: 1),
            () => Body(identity, citations: [citation]), () => Body(null, noEvidence: false),
            () => Body(Guid.NewGuid(), count: 6, citations: Enumerable.Repeat(citation, 6).ToArray(), noEvidence: false)
        })
        {
            invalid();
            Assert.Equal("AI_ASSISTANT_INVALID_RESPONSE", (await Assert.ThrowsAsync<BusinessException>(Send)).Code);
        }
        Body(Guid.NewGuid(), count: 5, citations: Enumerable.Repeat(citation, 5).ToArray(), noEvidence: false);
        Assert.Equal(5, Assert.IsType<AiAnswerView>(await Send()).Citations!.Count);
    }

    [Theory]
    [InlineData(false, false, "AI_RATE_LIMITED", 429)]
    [InlineData(true, false, "AI_RATE_LIMITED", 429)]
    [InlineData(true, true, "AI_RATE_LIMITED", 429)]
    [InlineData(false, false, "AI_OUTPUT_TRUNCATED", 503)]
    [InlineData(true, false, "AI_OUTPUT_TRUNCATED", 503)]
    [InlineData(true, true, "AI_OUTPUT_TRUNCATED", 503)]
    public async Task RateAndTruncationCodesSurviveHttpAndStreamErrors(bool streaming, bool errorEvent, string code, int status)
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["AiAssistant:SourceTypes:0"] = "ASSOCIATION_DOCUMENT", ["AiAssistant:AssociationDocumentSourceType"] = "ASSOCIATION_DOCUMENT", ["AiAssistant:TopK"] = "3",
            ["AiContext:BaseUrl"] = "http://localhost:5901/", ["AiContext:AllowedAuthority"] = "localhost:5901", ["AiContext:AllowLocalHttp"] = "true",
            ["AiServiceAuthentication:Issuer"] = "https://issuer.test", ["AiServiceAuthentication:Audience"] = "ai-service",
            ["AiServiceAuthentication:KeyId"] = "test-company", ["AiServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        var store = new MembershipBenefitTests.Store();
        store.Rows.Add(new AssociationAiPolicy { ScopeKey = "PLATFORM", Disclaimer = "Policy", NoEvidenceMessage = "No evidence" });
        var transport = new Transport {
            Status = errorEvent ? HttpStatusCode.OK : (HttpStatusCode)(status == 429 ? 429 : 502),
            Media = errorEvent ? "text/event-stream" : "application/json",
            Body = errorEvent ? "event: error\ndata: " + JsonSerializer.Serialize(new { code }) + "\n\n" : JsonSerializer.Serialize(new { code })
        };
        using var client = new AiAssistantClient(new HttpClient(transport), config, new Environment(), TimeProvider.System, store);
        var error = await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer,
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), new("Question", Guid.NewGuid()), default,
            streaming ? (_, _) => Task.CompletedTask : null));
        Assert.Equal(status, error.Status);
        Assert.Equal(code, error.Code);
    }

    [Fact]
    public async Task UsesSignedOwningService_ExactSnakeContract_AndAllowlistedResponse()
    {
        using var rsa = RSA.Create(2048); var actor = Guid.NewGuid(); var tenant = Guid.NewGuid(); var conversation = Guid.NewGuid();
        var requestId = Guid.NewGuid(); var execution = Guid.NewGuid(); var transport = new Transport();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            ["AiAssistant:SourceTypes:0"]="COMPANY_PUBLIC_PROFILE", ["AiAssistant:SourceTypes:1"]="ASSOCIATION_PROFILE", ["AiAssistant:SourceTypes:2"]="ASSOCIATION_DOCUMENT",
            ["AiAssistant:AssociationDocumentSourceType"]="ASSOCIATION_DOCUMENT", ["AiAssistant:TopK"]="3",
            ["AiContext:BaseUrl"]="http://localhost:5901/", ["AiContext:AllowedAuthority"]="localhost:5901", ["AiContext:AllowLocalHttp"]="true",
            ["AiServiceAuthentication:Issuer"]="https://issuer.test", ["AiServiceAuthentication:Audience"]="ai-service",
            ["AiServiceAuthentication:KeyId"]="test-company", ["AiServiceAuthentication:PrivateKeyPem"]=rsa.ExportPkcs8PrivateKeyPem()
        }).Build();
        transport.Body = JsonSerializer.Serialize(new { execution_id=execution, status="SUCCEEDED", content="answer", duplicate=false, credential="must-not-leak" });
        var store = new MembershipBenefitTests.Store();
        store.Rows.Add(new BizConnect.CompanyMembership.Domain.Entities.AssociationAiPolicy { ScopeKey = "PLATFORM", Disclaimer = "policy from database", NoEvidenceMessage = "No evidence from database" });
        var activeDocument = Guid.NewGuid(); var inactiveDocument = Guid.NewGuid(); var foreignDocument = Guid.NewGuid();
        store.Rows.AddRange([
            new AssociationKnowledgeDocument { DocumentId = activeDocument, TenantId = tenant, Status = KnowledgeDocumentStatus.ACTIVE, Title = "Tenant rules" },
            new AssociationKnowledgeDocument { DocumentId = inactiveDocument, TenantId = tenant, Status = KnowledgeDocumentStatus.INACTIVE },
            new AssociationKnowledgeDocument { DocumentId = foreignDocument, TenantId = Guid.NewGuid(), Status = KnowledgeDocumentStatus.ACTIVE },
        ]);
        using var client = new AiAssistantClient(new HttpClient(transport), config, new Environment(), TimeProvider.System, store);
        var response = Assert.IsType<AiAnswerView>(await client.SendAsync(AiAssistantOperation.Answer, tenant, actor, conversation, new("question",requestId),default));
        Assert.Equal("policy from database",response.Disclaimer);
        Assert.Equal(execution,response.ExecutionId); Assert.Equal("answer",response.Content);
        Assert.DoesNotContain("must-not-leak",JsonSerializer.Serialize(response));
        Assert.Equal("/internal/ai/assistant/answer",transport.Path);
        using var body = JsonDocument.Parse(transport.RequestBody!);
        Assert.Equal(actor.ToString("D"),body.RootElement.GetProperty("external_actor_id").GetString());
        Assert.Equal(tenant.ToString("D"),body.RootElement.GetProperty("tenant_id").GetString());
        Assert.Equal(3, body.RootElement.GetProperty("top_k").GetInt32());
        Assert.Equal(new[] { "ASSOCIATION_DOCUMENT" }, body.RootElement.GetProperty("source_types").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal(new[] { activeDocument.ToString("D") }, body.RootElement.GetProperty("association_document_ids").EnumerateArray().Select(x => x.GetString()));
        Assert.Equal("No evidence from database", body.RootElement.GetProperty("no_evidence_message").GetString());
        Assert.Equal($"assistant:{actor:D}:{requestId:D}",transport.Idempotency);
        object Citation(string type, Guid source, Guid document) => new {
            source_type = type, external_source_id = source.ToString("D"), external_document_id = document.ToString("D"),
            title = (string?)null, excerpt = "Quy định có trong tài liệu", score = 0.9, source_version = "1" };
        transport.Body = JsonSerializer.Serialize(new { execution_id=execution, status="SUCCEEDED", content="answer", duplicate=false,
            citations = new[] { Citation("ASSOCIATION_DOCUMENT", tenant, activeDocument) } });
        var cited = Assert.IsType<AiAnswerView>(await client.SendAsync(AiAssistantOperation.Answer,tenant,actor,conversation,new("question",requestId),default));
        Assert.Equal("Tenant rules", Assert.Single(cited.Citations!).Title);
        foreach (var invalid in new[] {
            Citation("COMPANY_PUBLIC_PROFILE", tenant, activeDocument),
            Citation("ASSOCIATION_DOCUMENT", Guid.NewGuid(), activeDocument),
            Citation("ASSOCIATION_DOCUMENT", tenant, inactiveDocument),
            Citation("ASSOCIATION_DOCUMENT", tenant, foreignDocument),
        })
        {
            transport.Body = JsonSerializer.Serialize(new { execution_id=execution, status="SUCCEEDED", content="answer", duplicate=false, citations=new[] { invalid } });
            var rejected = await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer,tenant,actor,conversation,new("question",requestId),default));
            Assert.Equal("AI_ASSISTANT_INVALID_RESPONSE", rejected.Code);
        }
        transport.Body = JsonSerializer.Serialize(new { execution_id=execution, status="FAILED", content="untrusted", duplicate=false });
        await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer,tenant,actor,conversation,new("question",requestId),default));

        var pieces = new List<string>();
        transport.Media = "text/event-stream";
        transport.Body = "event: delta\ndata: {\"text\":\"Phí \"}\n\nevent: delta\ndata: {\"text\":\"1.200.000 đ\"}\n\n"
            + "event: done\ndata: " + JsonSerializer.Serialize(new { execution_id=execution, status="SUCCEEDED", content="Phí 1.200.000 đ", duplicate=false }) + "\n\n";
        var streamed = Assert.IsType<AiAnswerView>(await client.SendAsync(AiAssistantOperation.Answer, tenant, actor, conversation,
            new("question",requestId), default, (text, _) => { pieces.Add(text); return Task.CompletedTask; }));
        Assert.Equal(["Phí ", "1.200.000 đ"], pieces);
        Assert.Equal("Phí 1.200.000 đ", streamed.Content); Assert.Equal("policy from database", streamed.Disclaimer);
        Assert.Equal("/internal/ai/assistant/answer/stream", transport.Path);

        transport.Body = "event: delta\ndata: {\"text\":\"Một phần\"}\n\nevent: error\ndata: {\"code\":\"AI_ASSISTANT_INVALID_RESPONSE\"}\n\n";
        var failure = await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer, tenant, actor, conversation,
            new("question",requestId), default, (_, _) => Task.CompletedTask));
        Assert.Equal("AI_ASSISTANT_INVALID_RESPONSE", failure.Code);
        transport.Body = "event: error\ndata: {\"code\":\"UNTRUSTED_UPSTREAM_DETAIL\"}\n\n";
        var unknown = await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer, tenant, actor, conversation,
            new("question",requestId), default, (_, _) => Task.CompletedTask));
        Assert.Equal("AI_ASSISTANT_UNAVAILABLE", unknown.Code);
        transport.Body = "event: delta\ndata: {\"text\":\"cắt ngang\"}\n\n";
        await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer, tenant, actor, conversation,
            new("question",requestId), default, (_, _) => Task.CompletedTask));
        transport.Media = "application/json"; transport.Status = HttpStatusCode.ServiceUnavailable;
        transport.Body = "{\"code\":\"AI_ASSISTANT_INVALID_RESPONSE\"}";
        var invalidHttp = await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer, tenant, actor, conversation,
            new("question",requestId), default));
        Assert.Equal("AI_ASSISTANT_INVALID_RESPONSE", invalidHttp.Code);
    }
    private sealed class Transport : HttpMessageHandler
    {
        public HttpStatusCode Status = HttpStatusCode.OK; public string Body = ""; public string Media = "application/json"; public string? RequestBody; public string? Path; public string? Idempotency;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("Bearer",request.Headers.Authorization?.Scheme);
            Path=request.RequestUri!.AbsolutePath; RequestBody=await request.Content!.ReadAsStringAsync(ct);
            Idempotency=request.Headers.GetValues("Idempotency-Key").Single();
            return new HttpResponseMessage(Status) { Content=new StringContent(Body,Encoding.UTF8,Media) };
        }
    }
    private sealed class Environment : IHostEnvironment
    {
        public string EnvironmentName { get; set; }="Development";
        public string ApplicationName { get; set; }="test";
        public string ContentRootPath { get; set; }=".";
        public IFileProvider ContentRootFileProvider { get; set; }=new NullFileProvider();
    }
}
