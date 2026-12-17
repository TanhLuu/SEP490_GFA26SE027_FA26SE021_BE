using BizConnect.B2BNetworking.Application.Common;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.B2BNetworking.Application.Features.Matching;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.B2BNetworking.Infrastructure.External;

/// <summary>
/// AI Service matching over its internal contract. B2B stays the authority on eligibility:
/// it keeps the association's AI candidate pool equal to its eligible members (<c>PUT /internal/ai/match-candidates</c>
/// for new/changed profiles, <c>POST /internal/ai/match-candidates/deactivate</c> for members that left),
/// then asks AI to rank only its own <c>b2b:</c> candidates minus the subject's exclusions
/// (<c>POST /internal/ai/recommendations</c>) and keeps only allowed candidates.
/// Ranking uses PostgreSQL full-text relevance and reusable embeddings; generated explanations do not set ranks.
/// </summary>
public sealed class AiB2BMatchingClient(HttpClient http, IConfiguration config, IAiCandidateSyncStore sync,
    Microsoft.AspNetCore.Http.IHttpContextAccessor? context = null, ILogger<AiB2BMatchingClient>? logger = null) : IB2BMatchingAiClient
{
    public const string Subject = "b2b-networking-service";
    private const string CandidatePrefix = "b2b:";
    private const int ProjectionConcurrency = 8;
    // One candidate-pool sync per association at a time in this process.
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> TenantLocks = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(allowIntegerValues:false) },
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        MaxDepth = 32,
    };

    public Task<AiMatchingResult> RecommendCompaniesForNeedAsync(MatchingContext context, CancellationToken ct) => RecommendAsync(context, ct);


    public async Task<RecommendationExplanationView> ExplainAsync(MatchingContext matching, Guid company, Guid matchedPostId, long matchedPostVersion, Guid clientRequestId, CancellationToken ct)
    {
        // Re-derive a current, tenant-scoped run; clients never supply AI result identities or subject text.
        var candidate = matching.Candidates.SingleOrDefault(x => x.CompanyId == company) ?? throw new RequestFailure(404, "RECOMMENDATION_NOT_FOUND");
        // Stable per evidence snapshot; reopening the page does not spend another generation.
        var requestedPost = MatchingEvidence.ExactPost(matchedPostId, matchedPostVersion, matching.Subject.Classification, candidate.Posts)
            ?? throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var snapshot = MatchingText.Hash($"trade-v5:{matching.TenantId:D}:{matching.Subject.SubjectId:D}:{company:D}:{requestedPost.BusinessNeedId:D}:{requestedPost.SourceVersion}:{matching.Subject.SubjectVersion}:{matching.Subject.CategoryCode}:{matching.Subject.ParentCategoryCode}:{matching.CandidateSetVersion}:{MatchingText.Query(matching.Subject)}:{MatchingText.ProfileVersion(candidate)}");
        var ranked = await RecommendAsync(matching, ct, $"rank-explain:{snapshot}");
        var item = ranked.Items.SingleOrDefault(x => x.CompanyId == company);
        if (item?.RecommendationResultId is not { } result || ranked.RecommendationRunId is not { } run ||
            item.MatchedPostId != requestedPost.BusinessNeedId || item.MatchedPostVersion != requestedPost.SourceVersion)
            throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var related = MatchingEvidence.ExactPost(matchedPostId, matchedPostVersion, matching.Subject.Classification, candidate.Posts)
            ?? throw new RequestFailure(409, "RECOMMENDATION_CHANGED");
        var (root, token) = Destination();
        var answer = await SendAsync<ExplanationResponse>(HttpMethod.Post, root, token, "internal/ai/recommendations/explain", new
        {
            tenant_id = matching.TenantId, recommendation_run_id = run, recommendation_result_id = result,
            matched_post_id = related.BusinessNeedId, matched_post_version = related.SourceVersion,
            subject_text = MatchingText.Query(matching.Subject), matched_post_text = MatchingEvidence.Text(related)
        }, ct, $"explain:{snapshot}");
        if (string.IsNullOrWhiteSpace(answer.ExplanationText) || answer.ExplanationText.Length > 8000)
            throw new RequestFailure(502, "AI_MATCHING_INVALID_RESPONSE");
        return new(answer.ExplanationText, answer.Duplicate);
    }

    private async Task<AiMatchingResult> RecommendAsync(MatchingContext matching, CancellationToken ct, string? idempotencyKey = null)
    {
        var (root, token) = Destination();
        var empty = new AiMatchingResult(matching.TenantId, matching.Subject.SubjectType, matching.Subject.SubjectId, []);

        // 1. Make the AI pool for this association equal to its eligible members (only changes are sent).
        await SyncAsync(root, token, matching.TenantId, matching.Candidates.Concat(matching.ExcludedCompanies).ToArray(), ct);
        if (matching.Candidates.Count == 0) return empty;

        // 2. Rank B2B's own candidates only, without the subject's excluded companies (no slot is wasted on them).
        var query = MatchingText.Query(matching.Subject);
        var ranked = await SendAsync<RecommendationResponse>(HttpMethod.Post, root, token, "internal/ai/recommendations", new
        {
            tenant_id = matching.TenantId,
            owner_company_id = matching.OwnerCompanyId,
            subject_type = matching.Subject.SubjectType,
            external_subject_id = matching.Subject.SubjectId.ToString("D"),
            subject_version = MatchingText.Hash($"{matching.Subject.CategoryCode}:{matching.Subject.ParentCategoryCode}:{query}")[..32],
            query_text = query,
            top_k = Math.Clamp(matching.TopK, 1, 100),
            candidate_id_prefix = CandidatePrefix,
            subject_direction = matching.Subject.Classification is "BUY" or "SELL" ? matching.Subject.Classification : null,
            category_code = matching.Subject.CategoryCode,
            parent_category_code = matching.Subject.ParentCategoryCode,
            exclude_external_candidate_ids = matching.ExcludedCompanies.Select(x => External(x.CompanyId)).Take(1000).ToArray(),
        }, ct, idempotencyKey);
        if (ranked.TenantId != matching.TenantId || ranked.SubjectType != matching.Subject.SubjectType
            || ranked.ExternalSubjectId != matching.Subject.SubjectId.ToString("D") || ranked.Recommendations is null)
            throw new RequestFailure(502, "AI_MATCHING_INVALID_RESPONSE");

        // 3. Defense in depth: keep only the candidates B2B allowed, re-rank them 1..TopK.
        var allowed = matching.Candidates.Select(x => x.CompanyId).ToHashSet();
        var items = ranked.Recommendations
            .OrderBy(x => x.Rank)
            .Select(x => (Item: x, Id: CompanyId(x.ExternalCandidateId)))
            .Where(x => x.Id is { } id && allowed.Contains(id) && double.IsFinite(x.Item.Score) && x.Item.Score >= 0)
            .DistinctBy(x => x.Id)
            .Take(matching.TopK)
            .Select((x, index) => new AiCompanyRecommendation(x.Id!.Value, index + 1, x.Item.Score, RecommendationResultId: x.Item.RecommendationResultId, ScoreKind: x.Item.ScoreKind, MatchedPostId: x.Item.MatchedPostId, MatchedPostVersion: x.Item.MatchedPostVersion))
            .ToArray();
        return empty with { Items = items, RecommendationRunId = ranked.RecommendationRunId };
    }

    private async Task SyncAsync(Uri root, string token, Guid tenant, IReadOnlyList<MatchingCompany> members, CancellationToken ct)
    {
        var gate = TenantLocks.GetOrAdd(tenant, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            var stored = await sync.LoadAsync(tenant, ct);
            var resyncBefore = DateTimeOffset.UtcNow.AddHours(-Math.Clamp(config.GetValue("AiMatching:CandidateResyncHours", 24), 1, 720));
            var desired = members.DistinctBy(x => x.CompanyId).ToDictionary(x => x.CompanyId, x => (Company: x, Version: MatchingText.ProfileVersion(x)));
            var changed = desired.Values.Where(x => !stored.TryGetValue(x.Company.CompanyId, out var s) ||
                s.ProjectedVersion != x.Version || s.ProjectedAt < resyncBefore).ToArray();
            var removed = stored.Keys.Where(id => !desired.ContainsKey(id)).ToArray();
            var projected = new ConcurrentBag<AiCandidateSyncEntry>();
            var deactivated = new ConcurrentBag<Guid>();
            try
            {
                using var throttle = new SemaphoreSlim(ProjectionConcurrency);
                await Task.WhenAll(changed.Select(async x =>
                {
                    await throttle.WaitAsync(ct);
                    try
                    {
                        await SendAsync<JsonElement>(HttpMethod.Put, root, token, "internal/ai/match-candidates", new
                        {
                            tenant_id = tenant,
                            external_candidate_id = External(x.Company.CompanyId),
                            source_version = x.Version,
                            display_name = MatchingText.Limit(x.Company.DisplayName, 256),
                            profile_text = MatchingText.Profile(x.Company),
                            posts = (x.Company.Posts ?? []).Select(post => new {
                                external_post_id = post.BusinessNeedId, direction = post.Direction,
                                post_version = post.SourceVersion, content = MatchingText.Post(post),
                                category_code = post.CategoryCode, parent_category_code = post.ParentCategoryCode
                            }).ToArray(),
                        }, ct);
                        projected.Add(new(x.Company.CompanyId, x.Version, DateTimeOffset.UtcNow));
                    }
                    finally { throttle.Release(); }
                }).Concat(removed.Select(async id =>
                {
                    await throttle.WaitAsync(ct);
                    try
                    {
                        await SendAsync<JsonElement>(HttpMethod.Post, root, token, "internal/ai/match-candidates/deactivate",
                            new { tenant_id = tenant, external_candidate_id = External(id) }, ct);
                        deactivated.Add(id);
                    }
                    finally { throttle.Release(); }
                })));
            }
            finally
            {
                // Record whatever succeeded even if a later call failed, so the next sync resends only the rest.
                await sync.SaveAsync(tenant, projected.ToArray(), deactivated.ToArray(), CancellationToken.None);
            }
        }
        finally { gate.Release(); }
    }

    private (Uri Root, string Token) Destination()
    {
        var local = config["AiMatching:AllowLocalHttp"] == "true" && config["ASPNETCORE_ENVIRONMENT"] == "Development";
        if (!Uri.TryCreate(config["AiMatching:BaseUrl"], UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, config["AiMatching:AllowedAuthority"], StringComparison.OrdinalIgnoreCase) ||
            uri.AbsolutePath != "/" || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0 ||
            (uri.Scheme != "https" && !(local && uri.Scheme == "http" && (uri.IsLoopback || uri.Host == "ai-service"))))
            throw NotConfigured();
        var issuer = config["AiServiceAuthentication:Issuer"];
        var audience = config["AiServiceAuthentication:Audience"];
        var kid = config["AiServiceAuthentication:KeyId"];
        var pem = config["AiServiceAuthentication:PrivateKeyPem"];
        if (string.IsNullOrWhiteSpace(issuer) || string.IsNullOrWhiteSpace(audience) || string.IsNullOrWhiteSpace(kid)
            || string.IsNullOrWhiteSpace(pem)) throw NotConfigured();
        try
        {
            using var rsa = RSA.Create(); rsa.ImportFromPem(pem);
            if (rsa.KeySize < 2048) throw NotConfigured();
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            // Long enough for a first full pool sync of a large association.
            var token = new JsonWebTokenHandler { SetDefaultTimesOnTokenCreation = false }.CreateToken(new SecurityTokenDescriptor
            {
                Issuer = issuer, Audience = audience, TokenType = "JWT",
                Claims = new Dictionary<string, object> { ["sub"] = Subject, ["service"] = Subject,
                    ["iat"] = now, ["nbf"] = now, ["exp"] = now + 300, ["jti"] = Guid.NewGuid().ToString("D") },
                SigningCredentials = new(new RsaSecurityKey(rsa) { KeyId = kid, CryptoProviderFactory = new() { CacheSignatureProviders = false } },
                    SecurityAlgorithms.RsaSha256)
            });
            return (uri, token);
        }
        catch (Exception error) when (error is CryptographicException or ArgumentException) { throw NotConfigured(); }
    }

    private async Task<T> SendAsync<T>(HttpMethod method, Uri root, string token, string path, object body, CancellationToken ct, string? idempotencyKey = null)
    {
        try
        {
            using var request = new HttpRequestMessage(method, new Uri(root, path));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            if (idempotencyKey is not null) request.Headers.Add("Idempotency-Key", idempotencyKey);
            var correlation = context?.HttpContext?.TraceIdentifier;
            request.Headers.Add("X-Correlation-Id",
                correlation is { Length: > 0 and <= 128 } && correlation.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or ':' or '-')
                    ? correlation : Guid.NewGuid().ToString("D"));
            request.Content = JsonContent.Create(body, body.GetType(), options: Json);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (response.Content.Headers.ContentLength > 1048576) throw Unavailable();
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            using var buffer = new MemoryStream(); var block = new byte[8192]; int read;
            while ((read = await stream.ReadAsync(block, ct)) > 0)
            {
                if (buffer.Length + read > 1048576) throw Unavailable();
                buffer.Write(block, 0, read);
            }
            if (!response.IsSuccessStatusCode)
            {
                using var problem = JsonDocument.Parse(buffer.ToArray());
                var code = problem.RootElement.TryGetProperty("code", out var value) ? value.GetString() : null;
                logger?.LogWarning("AI Service refused {Path} with {Status} {Code}", path, (int)response.StatusCode, code);
                if (code == "AI_MATCH_INDEXING_IN_PROGRESS") throw new RequestFailure(503, "AI_MATCHING_INDEXING_IN_PROGRESS");
                if (code is "AI_RATE_LIMITED" or "AI_BUSY") throw new RequestFailure(code == "AI_RATE_LIMITED" ? 429 : 503, code);
                // Switched off on purpose (provider, model or the association's AI policy), not an outage.
                // Models come from the platform-wide AI configuration: a disabled provider leaves every association without one.
                if (code is "AI_PROVIDER_DISABLED" or "AI_PROVIDER_CONFIGURATION_INVALID" or "AI_MODEL_DISABLED" or "AI_MODEL_NOT_CONFIGURED")
                    throw new RequestFailure(503, MatchingAvailabilityCodes.Disabled);
                if (code is "AI_ENTITLEMENT_DENIED" or "AI_TENANT_DISABLED" or "AI_TENANT_NOT_CONFIGURED")
                    throw new RequestFailure(503, MatchingAvailabilityCodes.TenantDisabled);
                throw Unavailable();
            }
            return JsonSerializer.Deserialize<T>(buffer.ToArray(), Json) ?? throw Unavailable();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Unavailable(); }
        catch (Exception error) when (error is HttpRequestException or JsonException) { throw Unavailable(); }
    }

    internal static string External(Guid company) => CandidatePrefix + company.ToString("D");

    internal static Guid? CompanyId(string? external) =>
        external is not null && external.StartsWith(CandidatePrefix, StringComparison.Ordinal)
        && Guid.TryParseExact(external[CandidatePrefix.Length..], "D", out var id) ? id : null;

    private static RequestFailure NotConfigured() => new(503, MatchingAvailabilityCodes.NotConfigured);
    private static RequestFailure Unavailable() => new(503, "AI_MATCHING_UNAVAILABLE");

    private sealed record RecommendationResponse(Guid? RecommendationRunId, Guid TenantId, string SubjectType, string ExternalSubjectId,
        IReadOnlyList<RankedCandidate>? Recommendations);
    private sealed record RankedCandidate(string ExternalCandidateId, int Rank, double Score, Guid? RecommendationResultId = null, string ScoreKind = "LEXICAL_FTS", Guid? MatchedPostId = null, long? MatchedPostVersion = null);
    private sealed record ExplanationResponse(string ExplanationText, bool Duplicate);
}
