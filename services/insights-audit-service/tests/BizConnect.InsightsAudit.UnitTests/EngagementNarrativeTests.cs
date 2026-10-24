using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class EngagementNarrativeTests
{
    private sealed class Snapshot(bool exists = true) : IEngagementAssessmentFacts
    {
        public Task<MemberAssessmentFacts> ReadAsync(Guid tenant,Guid company,bool financialRead,Guid correlation,CancellationToken ct) => exists
            ? Task.FromResult(new MemberAssessmentFacts(tenant,company,Guid.NewGuid(),"Công ty kiểm thử",[],DateTimeOffset.UtcNow.AddDays(-30),DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow.AddDays(20),false,0,financialRead,null,null,
                MemberAssessmentContract.Codes.Select(code=>new MemberActivity(code,0,null,true)).ToArray()))
            : throw new InsightsFailure(422,"ENGAGEMENT_DATA_INSUFFICIENT");
    }
    private static object Assessment() => new {observations=new[]{"Chưa ghi nhận hoạt động phù hợp."},suggested_actions=new[]{"Nên trao đổi nhu cầu của doanh nghiệp."}};

    private sealed class Replies(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Equal("/internal/ai/engagement/analyze", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            return Task.FromResult(reply());
        }
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string keyPath = Path.GetTempFileName();
        private readonly HttpClient http;
        public AiEngagementNarrative Narrative { get; }
        public Fixture(Func<HttpResponseMessage> reply, IEngagementAssessmentFacts? snapshot = null)
        {
            using var rsa = RSA.Create(2048);
            File.WriteAllText(keyPath, rsa.ExportPkcs8PrivateKeyPem());
            http = new(new Replies(reply));
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OwnerSync:Issuer"] = "narrative-tests", ["OwnerSync:KeyId"] = "narrative-tests",
                ["OwnerSync:PrivateKeyPath"] = keyPath,
                ["OwnerSync:ai-service:BaseUrl"] = "https://ai.invalid/",
                ["OwnerSync:ai-service:AllowedAuthority"] = "ai.invalid"
            }).Build();
            Narrative = new(http, new OwnerProjectionSync(http, config, null!, TimeProvider.System), snapshot ?? new Snapshot());
        }
        public void Dispose() { http.Dispose(); File.Delete(keyPath); }
    }

    [Theory]
    [InlineData("AI_CONTEXT_NOT_FOUND", 422)]
    [InlineData("AI_ANALYSIS_LIMIT_REACHED", 422)]
    [InlineData("AI_PROVIDER_TIMEOUT", 504)]
    [InlineData("AI_MODEL_NOT_CONFIGURED", 503)]
    [InlineData("AI_CONTEXT_PERSISTENCE_UNAVAILABLE", 503)]
    [InlineData("AI_ENTITLEMENT_DENIED", 403)]
    public async Task KnownFailuresReachTheCallerWithoutUpstreamMessages(string code, int status)
    {
        using var fixture = new Fixture(() => new(HttpStatusCode.ServiceUnavailable)
        { Content = JsonContent.Create(new { code, message = "untrusted-sensitive-upstream" }) });
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => fixture.Narrative.AnalyzeAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), default));
        Assert.Equal(code, error.Code); Assert.Equal(status, error.Status);
        Assert.DoesNotContain("untrusted-sensitive-upstream", error.ToString());
    }

    [Fact]
    public async Task UnknownFailureCodesAreNotEchoed()
    {
        using var fixture = new Fixture(() => new(HttpStatusCode.BadRequest)
        { Content = JsonContent.Create(new { code = "unknown-sensitive-code", message = "untrusted-sensitive-upstream" }) });
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => fixture.Narrative.AnalyzeAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), default));
        Assert.Equal("AI_DEPENDENCY_UNAVAILABLE", error.Code);
        Assert.DoesNotContain("sensitive", error.ToString());
    }

    [Fact]
    public async Task ClientTimeoutIsReportedSeparatelyFromUnavailableDependency()
    {
        using var fixture = new Fixture(() => throw new TaskCanceledException());
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => fixture.Narrative.AnalyzeAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), default));
        Assert.Equal("AI_DEPENDENCY_TIMEOUT", error.Code); Assert.Equal(504, error.Status);
    }

    [Fact]
    public async Task SuccessfulNarrativeStillUsesTheExistingResponseContract()
    {
        var id = Guid.NewGuid();
        using var fixture = new Fixture(() => new(HttpStatusCode.OK)
        { Content = JsonContent.Create(new { analysis_id = id, engagement_level = "LOW", rationale_text = "Đánh giá từ dữ liệu đã cung cấp.", duplicate = false, assessment = Assessment() }) });
        var result = await fixture.Narrative.AnalyzeAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), default);
        Assert.Equal(id, result.AnalysisId); Assert.Equal("UNKNOWN", result.EngagementLevel);
    }

    [Fact]
    public async Task InsufficientActivityDoesNotCallTheModel()
    {
        using var fixture = new Fixture(() => throw new InvalidOperationException("Provider must not be called"), new Snapshot(exists:false));
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => fixture.Narrative.AnalyzeAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), default));
        Assert.Equal(422,error.Status);
    }

    [Fact]
    public async Task PreparationContainsRawFactsWithoutAnAssumedScoreOrLoginSignal()
    {
        using var fixture = new Fixture(() => throw new InvalidOperationException("Provider must not be called"));
        var prepared=await fixture.Narrative.PrepareAsync(Guid.NewGuid(),Guid.NewGuid(),Guid.NewGuid(),default);
        using var summary=JsonDocument.Parse(prepared.InteractionSummaryJson);
        Assert.False(summary.RootElement.TryGetProperty("activity_score",out _));
        Assert.DoesNotContain("OWNER_SIGNED_IN",prepared.InteractionSummaryJson);
        Assert.Equal(4,summary.RootElement.GetProperty("activities").GetArrayLength());
        Assert.Equal("UNKNOWN",prepared.ExpectedLevel);
    }

    [Fact]
    public async Task MissingStructuredAssessmentIsRejected()
    {
        using var fixture = new Fixture(() => new(HttpStatusCode.OK)
        { Content = JsonContent.Create(new { analysis_id = Guid.NewGuid(), engagement_level = "HIGH", rationale_text = "Different classification", duplicate = false }) });
        var error = await Assert.ThrowsAsync<InsightsFailure>(() => fixture.Narrative.AnalyzeAsync(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), default));
        Assert.Equal(502, error.Status); Assert.Equal("AI_ENGAGEMENT_INVALID_RESPONSE", error.Code);
    }
}
