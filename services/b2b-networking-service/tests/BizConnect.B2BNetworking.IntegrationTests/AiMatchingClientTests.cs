using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Application.Matching;
using BizConnect.B2BNetworking.Infrastructure.Matching;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class AiMatchingClientTests
{
    private static readonly Guid Need = Guid.NewGuid();

    private static MatchingCompany Company(string name, string description, long version = 1) =>
        new(Guid.NewGuid(), name, description, version,
            [new MatchingIndustry(Guid.NewGuid(), "Phần mềm")]);

    private static MatchingContext Context(Guid tenant, int topK, MatchingCompany[] candidates, params MatchingCompany[] excluded) =>
        new(tenant, new MatchingSubject("NEED", Need, "Cần đối tác ERP", "Triển khai phần mềm kế toán", "BUY"), topK, candidates, excluded);

    private static IConfiguration Config(RSA rsa, bool configured = true) => new ConfigurationBuilder().AddInMemoryCollection(
        new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Development",
            ["AiMatching:BaseUrl"] = configured ? "http://localhost:5901/" : null,
            ["AiMatching:AllowedAuthority"] = "localhost:5901",
            ["AiMatching:AllowLocalHttp"] = "true",
            ["AiServiceAuthentication:Issuer"] = "https://issuer.test",
            ["AiServiceAuthentication:Audience"] = "ai-service",
            ["AiServiceAuthentication:KeyId"] = "b2b-ai-test",
            ["AiServiceAuthentication:PrivateKeyPem"] = rsa.ExportPkcs8PrivateKeyPem(),
        }).Build();

    private static object Ranked(Guid tenant, params object[] items) => new
    {
        recommendation_run_id = Guid.NewGuid(), tenant_id = tenant, subject_type = "NEED",
        external_subject_id = Need.ToString("D"), subject_version = "v", duplicate = false, candidate_count = items.Length,
        recommendations = items
    };

    [Fact]
    public async Task ProjectsTheWholeMemberPool_RanksOwnCandidatesWithoutExcluded_AndKeepsOnlyAllowed()
    {
        using var rsa = RSA.Create(2048);
        var tenant = Guid.NewGuid();
        var a = Company("Alpha ERP", "Phần mềm kế toán");
        var b = Company("Beta Logistics", "Vận tải");
        var c = Company("Gamma Soft", "Tư vấn ERP");
        var owner = Company("Owner", "Chủ nhu cầu");
        // AI may still return unexpected ids (other namespaces, unknown or excluded companies); they must be dropped.
        var ai = new FakeAi(_ => Ranked(tenant,
            new { external_candidate_id = "cm:" + a.CompanyId, rank = 1, score = 0.9 },
            new { external_candidate_id = "b2b:" + owner.CompanyId, rank = 2, score = 0.8 },
            new { external_candidate_id = "b2b:" + c.CompanyId, rank = 3, score = 0.6 },
            new { external_candidate_id = "b2b:" + Guid.NewGuid(), rank = 4, score = 0.5 },
            new { external_candidate_id = "b2b:" + a.CompanyId, rank = 5, score = 0.4 },
            new { external_candidate_id = "b2b:" + b.CompanyId, rank = 6, score = 0.1 }));
        var store = new MemorySyncStore();
        var client = new AiB2BMatchingClient(new HttpClient(ai), Config(rsa), store);

        var result = await client.RecommendCompaniesForNeedAsync(Context(tenant, 2, [a, b, c], owner), default);

        Assert.Equal(tenant, result.TenantId); Assert.Equal(Need, result.SubjectId); Assert.Equal("NEED", result.SubjectType);
        Assert.Equal([c.CompanyId, a.CompanyId], result.Items.Select(x => x.CompanyId));
        Assert.Equal([1, 2], result.Items.Select(x => x.Rank));
        Assert.Equal(0.6, result.Items[0].LexicalScore);
        Assert.NotNull(result.RecommendationRunId);

        // The owner is part of the association pool (it is a candidate for other members' needs).
        var puts = ai.Requests.Where(x => x.Method == HttpMethod.Put).ToArray();
        Assert.All(puts, x => Assert.Equal("/internal/ai/match-candidates", x.Path));
        var projected = puts.Select(x => JsonDocument.Parse(x.Body).RootElement).ToArray();
        Assert.Equal(new[] { a, b, c, owner }.Select(x => "b2b:" + x.CompanyId).Order(),
            projected.Select(x => x.GetProperty("external_candidate_id").GetString()).Order());
        Assert.All(projected, x => Assert.StartsWith("profile7.1.", x.GetProperty("source_version").GetString()));
        Assert.Contains(projected, x => x.GetProperty("profile_text").GetString()!.Contains("Phần mềm kế toán"));
        Assert.Equal(4, store.Rows[tenant].Count);

        var post = Assert.Single(ai.Requests, x => x.Path == "/internal/ai/recommendations");
        var body = JsonDocument.Parse(post.Body).RootElement;
        Assert.Equal(tenant, body.GetProperty("tenant_id").GetGuid());
        Assert.Equal("NEED", body.GetProperty("subject_type").GetString());
        Assert.Contains("Triển khai phần mềm kế toán", body.GetProperty("query_text").GetString());
        Assert.Equal(2, body.GetProperty("top_k").GetInt32());
        Assert.Equal("b2b:", body.GetProperty("candidate_id_prefix").GetString());
        Assert.Equal(["b2b:" + owner.CompanyId], body.GetProperty("exclude_external_candidate_ids").EnumerateArray().Select(x => x.GetString()));

        // Signed service identity for the AI trusted-key ring; correlation header always present.
        Assert.All(ai.Requests, x => Assert.False(string.IsNullOrWhiteSpace(x.Correlation)));
        var token = new JsonWebToken(ai.Requests[0].Token);
        Assert.Equal("b2b-networking-service", token.Subject); Assert.Equal("b2b-ai-test", token.Kid);
        Assert.Equal("ai-service", Assert.Single(token.Audiences));
        Assert.True(token.ValidTo - token.IssuedAt <= TimeSpan.FromSeconds(300));
    }

    [Fact]
    public async Task SyncSendsOnlyChangedProfiles_AndDeactivatesMembersThatLeft()
    {
        using var rsa = RSA.Create(2048);
        var tenant = Guid.NewGuid();
        var ai = new FakeAi(_ => Ranked(tenant));
        var store = new MemorySyncStore();
        var client = new AiB2BMatchingClient(new HttpClient(ai), Config(rsa), store);
        var alpha = Company("Alpha", "Phần mềm"); var beta = Company("Beta", "Vận tải");

        await client.RecommendCompaniesForNeedAsync(Context(tenant, 5, [alpha, beta]), default);
        Assert.Equal(2, ai.Count(HttpMethod.Put));

        ai.Requests.Clear();
        await client.RecommendCompaniesForNeedAsync(Context(tenant, 5, [alpha, beta]), default);
        Assert.Equal(0, ai.Count(HttpMethod.Put));                       // unchanged pool: nothing re-projected

        ai.Requests.Clear();
        var changed = alpha with { Description = "Phần mềm và tư vấn" };
        await client.RecommendCompaniesForNeedAsync(Context(tenant, 5, [changed]), default);
        var put = Assert.Single(ai.Requests, x => x.Method == HttpMethod.Put);
        Assert.Contains(alpha.CompanyId.ToString("D"), put.Body);
        var deactivate = Assert.Single(ai.Requests, x => x.Path == "/internal/ai/match-candidates/deactivate");
        Assert.Contains("b2b:" + beta.CompanyId, deactivate.Body);
        Assert.Equal([alpha.CompanyId], store.Rows[tenant].Keys);
        Assert.NotEqual(MatchingText.ProfileVersion(alpha), store.Rows[tenant][alpha.CompanyId].ProjectedVersion);
    }

    [Fact]
    public async Task PartialSyncFailureKeepsSuccessfulProjections_AndFailuresAreTyped()
    {
        using var rsa = RSA.Create(2048);
        var tenant = Guid.NewGuid();
        var good = Company("Good", "Phần mềm"); var bad = Company("Bad", "Vận tải");
        var store = new MemorySyncStore();
        var flaky = new FakeAi(_ => Ranked(tenant), fail: r => r.Method == HttpMethod.Put && r.Body.Contains(bad.CompanyId.ToString("D")));
        var failed = await Assert.ThrowsAsync<RequestFailure>(() =>
            new AiB2BMatchingClient(new HttpClient(flaky), Config(rsa), store).RecommendCompaniesForNeedAsync(Context(tenant, 5, [good, bad]), default));
        Assert.Equal("AI_MATCHING_UNAVAILABLE", failed.Code);
        Assert.Equal([good.CompanyId], store.Rows[tenant].Keys);          // retried later: only "bad" is resent

        var silent = new FakeAi(_ => throw new InvalidOperationException("must not be called"));
        var empty = await new AiB2BMatchingClient(new HttpClient(silent), Config(rsa), new MemorySyncStore())
            .RecommendCompaniesForNeedAsync(Context(Guid.NewGuid(), 5, []), default);
        Assert.Empty(empty.Items); Assert.Empty(silent.Requests);

        var missing = await Assert.ThrowsAsync<RequestFailure>(() => new AiB2BMatchingClient(new HttpClient(silent), Config(rsa, configured: false),
            new MemorySyncStore()).RecommendCompaniesForNeedAsync(Context(tenant, 5, [good]), default));
        Assert.Equal(503, missing.Status); Assert.Equal("AI_MATCHING_NOT_CONFIGURED", missing.Code);

        var forbidden = new FakeAi(_ => null, fail: _ => true);
        var rejected = await Assert.ThrowsAsync<RequestFailure>(() => new AiB2BMatchingClient(new HttpClient(forbidden), Config(rsa),
            new MemorySyncStore()).RecommendCompaniesForNeedAsync(Context(tenant, 5, [good]), default));
        Assert.Equal("AI_MATCHING_UNAVAILABLE", rejected.Code);

        var wrongTenant = new FakeAi(_ => Ranked(Guid.NewGuid()));
        var invalid = await Assert.ThrowsAsync<RequestFailure>(() => new AiB2BMatchingClient(new HttpClient(wrongTenant), Config(rsa),
            new MemorySyncStore()).RecommendCompaniesForNeedAsync(Context(tenant, 5, [good]), default));
        Assert.Equal(502, invalid.Status); Assert.Equal("AI_MATCHING_INVALID_RESPONSE", invalid.Code);
    }

    [Fact]
    public async Task ExplanationUsesAuthorizedPostEvidenceAndStableSnapshotKeys()
    {
        using var rsa=RSA.Create(2048);var tenant=Guid.NewGuid();var run=Guid.NewGuid();var result=Guid.NewGuid();
        var post=new MatchingPost(Guid.NewGuid(),"SELL","Hộp giấy","Bao bì thực phẩm",new BizConnect.B2BNetworking.Domain.BusinessNeedTradeDetails(Quantity:500,UnitId:Guid.NewGuid()),"Cái");
        var candidate=Company("Nhà cung cấp","Sản xuất bao bì") with {Posts=[post]};
        var ai=new FakeAi(request=>request.RequestUri!.AbsolutePath.EndsWith("/explain",StringComparison.Ordinal)
            ?new {explanation_text="Bài bán có sản phẩm liên quan đến nhu cầu mua.",duplicate=false}
            :new {tenant_id=tenant,subject_type="NEED",external_subject_id=Need.ToString("D"),recommendation_run_id=run,recommendations=new[]{new {external_candidate_id="b2b:"+candidate.CompanyId,rank=1,score=0.8,score_kind="LEXICAL_FTS",recommendation_result_id=result,matched_post_id=post.BusinessNeedId,matched_post_version=post.SourceVersion}}});
        var client=new AiB2BMatchingClient(new HttpClient(ai),Config(rsa),new MemorySyncStore());
        var matching=Context(tenant,5,[candidate]);
        await client.ExplainAsync(matching,candidate.CompanyId,Guid.NewGuid(),default);
        await client.ExplainAsync(matching,candidate.CompanyId,Guid.NewGuid(),default);
        var explanations=ai.Requests.Where(x=>x.Path.EndsWith("/explain",StringComparison.Ordinal)).ToArray();
        Assert.Equal(explanations[0].Key,explanations[1].Key);Assert.StartsWith("explain:",explanations[0].Key);
        using var body=JsonDocument.Parse(explanations[0].Body);
        Assert.Contains("500 Cái",body.RootElement.GetProperty("matched_post_text").GetString());
        Assert.Equal(post.BusinessNeedId, body.RootElement.GetProperty("matched_post_id").GetGuid());
        Assert.Equal(post.SourceVersion, body.RootElement.GetProperty("matched_post_version").GetInt64());
        using var projection = JsonDocument.Parse(ai.Requests.First(x => x.Method == HttpMethod.Put).Body);
        Assert.Equal(post.BusinessNeedId, projection.RootElement.GetProperty("posts")[0].GetProperty("external_post_id").GetGuid());
        Assert.Equal(1,ai.Count(HttpMethod.Put));
        await client.ExplainAsync(matching with {Subject=matching.Subject with {Description="Nhu cầu mới",SubjectVersion=2}},candidate.CompanyId,Guid.NewGuid(),default);
        Assert.NotEqual(explanations[0].Key,ai.Requests.Last().Key);
    }

    private sealed class MemorySyncStore : IAiCandidateSyncStore
    {
        public Dictionary<Guid, Dictionary<Guid, AiCandidateSyncEntry>> Rows { get; } = [];
        public Task<IReadOnlyDictionary<Guid, AiCandidateSyncEntry>> LoadAsync(Guid tenant, CancellationToken ct) =>
            Task.FromResult<IReadOnlyDictionary<Guid, AiCandidateSyncEntry>>(Rows.TryGetValue(tenant, out var rows)
                ? new Dictionary<Guid, AiCandidateSyncEntry>(rows) : new Dictionary<Guid, AiCandidateSyncEntry>());
        public Task SaveAsync(Guid tenant, IReadOnlyCollection<AiCandidateSyncEntry> projected, IReadOnlyCollection<Guid> removed, CancellationToken ct)
        {
            if (!Rows.TryGetValue(tenant, out var rows)) Rows[tenant] = rows = [];
            foreach (var id in removed) rows.Remove(id);
            foreach (var entry in projected) rows[entry.CompanyId] = entry;
            return Task.CompletedTask;
        }
    }

    private sealed record Captured(HttpMethod Method, string Path, string Body, string Token, string? Correlation, string? Key);

    private sealed class FakeAi(Func<HttpRequestMessage, object?> rank, Func<Captured, bool>? fail = null) : HttpMessageHandler
    {
        public readonly List<Captured> Requests = [];
        public int Count(HttpMethod method) { lock (Requests) return Requests.Count(x => x.Method == method); }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
            var captured = new Captured(request.Method, request.RequestUri!.AbsolutePath, body, request.Headers.Authorization!.Parameter!,
                request.Headers.TryGetValues("X-Correlation-Id", out var values) ? values.Single() : null,
                request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null);
            lock (Requests) Requests.Add(captured);
            if (fail?.Invoke(captured) == true)
                return new(HttpStatusCode.Forbidden) { Content = new StringContent("{\"code\":\"AI_AUTH_CALLER_FORBIDDEN\"}", Encoding.UTF8, "application/json") };
            object? payload = captured.Path.StartsWith("/internal/ai/match-candidates", StringComparison.Ordinal)
                ? new { status = "APPLIED", is_active = captured.Method == HttpMethod.Put } : rank(request);
            return new(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json") };
        }
    }
}
