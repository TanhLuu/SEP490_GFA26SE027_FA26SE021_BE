using System.Net;
using System.Security.Cryptography;
using System.Text;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.AiAssistant;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.External;
using BizConnect.CompanyMembership.UnitTests.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Infrastructure;

public sealed class AiLanguageFailureTests
{
    [Theory]
    [InlineData("AI_ASSISTANT_VIETNAMESE_REQUIRED", false)]
    [InlineData("AI_ASSISTANT_SENSITIVE_REQUEST", false)]
    [InlineData("AI_ASSISTANT_VIETNAMESE_REQUIRED", true)]
    [InlineData("AI_ASSISTANT_SENSITIVE_REQUEST", true)]
    public async Task AssistantRefusalPreserves422AndCodeWithoutPublishingText(string code, bool stream)
    {
        var payload = stream ? $"event: error\ndata: {{\"code\":\"{code}\"}}\n\n" : $"{{\"code\":\"{code}\"}}";
        using var client = CreateClient(new StubResponse(
            stream ? HttpStatusCode.OK : HttpStatusCode.UnprocessableEntity, payload,
            stream ? "text/event-stream" : "application/json"));
        var published = new List<string>();
        var failure = await Assert.ThrowsAsync<BusinessException>(() => client.SendAsync(
            AiAssistantOperation.Answer, TestData.TenantId, TestData.AccountId, Guid.NewGuid(),
            new AiAssistantInput("Tóm tắt tài liệu.", Guid.NewGuid()), default,
            stream ? (text, _) => { published.Add(text); return Task.CompletedTask; } : null));
        Assert.Equal(422, failure.Status);
        Assert.Equal(code, failure.Code);
        Assert.Empty(published);
    }

    [Fact]
    public async Task DirectEvidenceCanHaveZeroReadingCalls()
    {
        var payload = $$"""
            {
              "execution_id":"{{Guid.NewGuid():D}}",
              "status":"SUCCEEDED",
              "content":"Hội phí được quy định trong tài liệu.",
              "duplicate":false,
              "retrieved_chunk_count":1,
              "read_coverage":{
                "documents_selected":1,"documents_read":1,"chunks_read":1,
                "chunks_available":1,"read_calls":0,"partial":false
              }
            }
            """;
        using var client = CreateClient(new StubResponse(HttpStatusCode.OK, payload, "application/json"));

        var result = await client.SendAsync(AiAssistantOperation.Answer, TestData.TenantId, TestData.AccountId,
            Guid.NewGuid(), new AiAssistantInput("Hội phí được quy định như thế nào?", Guid.NewGuid()), default);

        Assert.Equal(0, Assert.IsType<AiAnswerView>(result).ReadCoverage?.ReadCalls);
    }

    private static AiAssistantClient CreateClient(HttpMessageHandler handler)
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiContext:BaseUrl"] = "https://ai.example.test/",
            ["AiContext:AllowedAuthority"] = "ai.example.test",
            ["AiServiceAuthentication:PrivateKeyPem"] = rsa.ExportRSAPrivateKeyPem(),
            ["AiServiceAuthentication:Issuer"] = "unit-test",
            ["AiServiceAuthentication:Audience"] = "ai-service",
            ["AiServiceAuthentication:KeyId"] = "unit-key",
            ["AiAssistant:AssociationDocumentSourceType"] = "ASSOCIATION_DOCUMENT",
            ["AiAssistant:SourceTypes:0"] = "ASSOCIATION_DOCUMENT",
            ["AiAssistant:TopK"] = "5"
        }).Build();
        var store = new FakeCompanyStore();
        store.Seed(new AssociationAiPolicy
        {
            ScopeKey = "PLATFORM", Disclaimer = "Chỉ để tham khảo.",
            NoEvidenceMessage = "Chưa tìm thấy thông tin."
        });
        return new AiAssistantClient(new HttpClient(handler), config, new UnitEnvironment(),
            new TestClock(), store, new FakeKnowledge(store));
    }

    private sealed class StubResponse(HttpStatusCode status, string payload, string mediaType) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(payload, Encoding.UTF8, mediaType)
            });
    }

    private sealed class UnitEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "UnitTests";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
