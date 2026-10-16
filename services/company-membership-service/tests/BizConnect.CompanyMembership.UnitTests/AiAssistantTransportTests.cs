using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Infrastructure.Business;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;
namespace BizConnect.CompanyMembership.UnitTests;

public sealed class AiAssistantTransportTests
{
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
        Assert.Equal("No evidence from database", body.RootElement.GetProperty("no_evidence_message").GetString());
        Assert.Equal($"assistant:{actor:D}:{requestId:D}",transport.Idempotency);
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
        Assert.Equal("AI_ASSISTANT_UNAVAILABLE", failure.Code);
        transport.Body = "event: delta\ndata: {\"text\":\"cắt ngang\"}\n\n";
        await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(AiAssistantOperation.Answer, tenant, actor, conversation,
            new("question",requestId), default, (_, _) => Task.CompletedTask));
    }
    private sealed class Transport : HttpMessageHandler
    {
        public string Body = ""; public string Media = "application/json"; public string? RequestBody; public string? Path; public string? Idempotency;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("Bearer",request.Headers.Authorization?.Scheme);
            Path=request.RequestUri!.AbsolutePath; RequestBody=await request.Content!.ReadAsStringAsync(ct);
            Idempotency=request.Headers.GetValues("Idempotency-Key").Single();
            return new HttpResponseMessage(HttpStatusCode.OK) { Content=new StringContent(Body,Encoding.UTF8,Media) };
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
