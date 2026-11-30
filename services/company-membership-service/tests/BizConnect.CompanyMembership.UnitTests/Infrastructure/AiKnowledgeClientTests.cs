using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Infrastructure.External;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests.Infrastructure;

public sealed class AiKnowledgeClientTests
{
    [Theory]
    [InlineData("AI_DOCUMENT_INVALID_ENCODING", "AI_DOCUMENT_INVALID_ENCODING")]
    [InlineData("AI_DOCUMENT_UNSUPPORTED_STRUCTURE", "AI_DOCUMENT_UNSUPPORTED_STRUCTURE")]
    [InlineData("UNTRUSTED_PARSER_DETAIL", "AI_DOCUMENT_SYNC_UNAVAILABLE")]
    public async Task UploadPropagatesSafeDocumentErrorsWithoutLeakingUnknownParserErrors(string upstream, string expected)
    {
        using var rsa = RSA.Create(2048);
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AiContext:BaseUrl"] = "http://127.0.0.1:12345/",
            ["AiContext:AllowedAuthority"] = "127.0.0.1:12345",
            ["AiContext:AllowLocalHttp"] = "true",
            ["AiServiceAuthentication:PrivateKeyPem"] = rsa.ExportRSAPrivateKeyPem(),
            ["AiServiceAuthentication:Issuer"] = "synthetic-test",
            ["AiServiceAuthentication:Audience"] = "synthetic-ai",
            ["AiServiceAuthentication:KeyId"] = "synthetic-key",
            ["AiAssistant:AssociationDocumentSourceType"] = "ASSOCIATION_DOCUMENT"
        }).Build();
        using var handler = new RefusingHandler(upstream);
        using var client = new AiKnowledgeClient(new HttpClient(handler), config, new TestEnvironment(), TimeProvider.System);
        using var stream = new MemoryStream([0xFF, 0xFE, 0x41, 0x00]);

        var error = await Assert.ThrowsAsync<BusinessException>(() => client.UploadAsync(
            Guid.NewGuid(), Guid.NewGuid(), 1, "Synthetic policy", "policy.txt", "text/plain", stream, default));

        Assert.Equal(422, error.Status);
        Assert.Equal(expected, error.Code);
        Assert.Equal(1, handler.Calls);
    }

    private sealed class RefusingHandler(string code) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal("/internal/ai/context/files", request.RequestUri!.AbsolutePath);
            Assert.IsType<MultipartFormDataContent>(request.Content);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
            {
                Content = JsonContent.Create(new { code, message = "Untrusted diagnostic must not escape." })
            });
        }
    }

    private sealed class TestEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Development;
        public string ApplicationName { get; set; } = "Synthetic-test";
        public string ContentRootPath { get; set; } = ".";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
