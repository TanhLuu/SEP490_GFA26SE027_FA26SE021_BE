using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Xunit;

namespace BizConnect.InsightsAudit.UnitTests;

public sealed class PolicyEngagementAnalyzerTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 15, 8, 0, 0, TimeSpan.Zero);
    private const string CompanySource = "company-membership-service";
    private const string Community = "community-event-service";
    private const string B2B = "b2b-networking-service";
    private static readonly EffectiveSignal[] Signals = [
        new("OWNER_SIGNED_IN", "Login", "iam-service", "POSITIVE", 15, 1),
        new("EVENTS_ATTENDED", "Attendance", Community, "POSITIVE", 10, 3),
        new("COMMUNITY_PARTICIPATIONS", "Participation", Community, "POSITIVE", 5, 2),
        new("B2B_POSTS_PUBLISHED", "Posts", B2B, "POSITIVE", 5, 3),
        new("B2B_CONNECTIONS_MADE", "Connections", B2B, "POSITIVE", 10, 3)
    ];
    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }

    public class PolicyProxy : DispatchProxy
    {
        public Guid ExpectedTenant;
        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            Assert.Equal(nameof(IEngagementPolicyStore.EffectiveAsync), method!.Name);
            Assert.Equal(ExpectedTenant, args![0]);
            return Task.FromResult(new EffectivePolicy(null, 2, 30, 0, 70, 40, 30, true, 24, true, Signals));
        }
    }

    public class NoDatabaseProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? method, object?[]? args) =>
            throw new InvalidOperationException("Coordinator must not query persistence: " + method!.Name);
    }

    private sealed class Access : IInsightsPackagePolicy
    {
        public HashSet<string> Disabled { get; } = [];
        public Task RequireAsync(Guid tenant, string code, CancellationToken ct) =>
            Disabled.Contains(code) ? Task.FromException(new InsightsFailure(403, "PACKAGE_CAPABILITY_DISABLED")) : Task.CompletedTask;
    }

    private sealed class Fixture : IDisposable
    {
        private readonly string keyPath = Path.GetTempFileName();
        private readonly HttpClient http;
        public Guid Tenant { get; } = Guid.NewGuid();
        public Guid Company { get; } = Guid.NewGuid();
        public Guid Member { get; } = Guid.NewGuid();
        public Guid[] Packages { get; } = [Guid.NewGuid(), Guid.NewGuid()];
        public Access Access { get; } = new();
        public Replies Replies { get; }
        public PolicyEngagementAnalyzer Analyzer { get; }
        public Fixture()
        {
            using var rsa = RSA.Create(2048);
            File.WriteAllText(keyPath, rsa.ExportPkcs8PrivateKeyPem());
            var values = new Dictionary<string, string?> {
                ["OwnerSync:Issuer"] = "coordinator-tests", ["OwnerSync:KeyId"] = "coordinator-tests",
                ["OwnerSync:PrivateKeyPath"] = keyPath
            };
            foreach (var source in new[] { CompanySource, Community, B2B, "iam-service", "ai-service" })
            {
                values["OwnerSync:" + source + ":BaseUrl"] = "https://" + source + "/";
                values["OwnerSync:" + source + ":AllowedAuthority"] = source;
            }
            Replies = new(this); http = new(Replies);
            var policies = DispatchProxy.Create<IEngagementPolicyStore, PolicyProxy>();
            ((PolicyProxy)(object)policies).ExpectedTenant = Tenant;
            var owners = new OwnerProjectionSync(http, new ConfigurationBuilder().AddInMemoryCollection(values).Build(),
                DispatchProxy.Create<IReportingStore, NoDatabaseProxy>(), new Clock());
            Analyzer = new(http, owners, policies, new Clock(), Access);
        }
        public Task<AiRiskFact> Run() => Analyzer.AnalyzeAsync(Tenant, Company, Guid.NewGuid(), default);
        public void Dispose() { http.Dispose(); File.Delete(keyPath); }
    }

    private sealed class Replies(Fixture fixture) : HttpMessageHandler
    {
        public ConcurrentQueue<string> Sources { get; } = new();
        public ConcurrentDictionary<string, string> Queries { get; } = new();
        public Dictionary<string, decimal> Counts { get; } = Signals.ToDictionary(x => x.Code, _ => 1m);
        public Dictionary<string, bool> MemberAvailability { get; } = Signals.Where(x => x.Code != "OWNER_SIGNED_IN").ToDictionary(x => x.Code, _ => true);
        public Dictionary<string, bool> CommunityAvailability { get; } = new() { ["EVENTS_ATTENDED"] = true, ["COMMUNITY_PARTICIPATIONS"] = true };
        public Dictionary<string, decimal> OpportunityCounts { get; } = new() { ["EVENTS_ATTENDED"] = 3, ["COMMUNITY_PARTICIPATIONS"] = 2 };
        public MembershipRenewalFact Renewal = new("EXPIRING", Now.AddDays(10), false);
        public Action<string, Dictionary<string, object?>>? ChangeSource;
        public Action<Dictionary<string, object?>>? ChangeAi;
        public string? MissingSignal, UnavailableSource;
        public bool Unknown;
        public JsonElement Body;
        public int AiCalls;
        private bool memberRead;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var source = request.RequestUri!.Host;
            Sources.Enqueue(source);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            var token = new JsonWebTokenHandler().ReadJsonWebToken(request.Headers.Authorization.Parameter!);
            Assert.Equal(fixture.Tenant.ToString("D"), token.GetClaim("tenant").Value);
            Assert.Equal(source, Assert.Single(token.Audiences));
            Assert.Single(request.Headers.GetValues("X-Correlation-Id"));
            if (request.Method == HttpMethod.Get)
            {
                Assert.Equal("insights.read", token.GetClaim("scope").Value);
                Assert.Equal("/api/internal/insights/engagement-signals/" + fixture.Company.ToString("D"), request.RequestUri.AbsolutePath);
                Assert.Contains("tenantId=" + fixture.Tenant.ToString("D"), request.RequestUri.Query);
                Assert.Contains("start=" + Uri.EscapeDataString(Now.AddDays(-30).ToString("O")), request.RequestUri.Query);
                Assert.Contains("end=" + Uri.EscapeDataString(Now.ToString("O")), request.RequestUri.Query);
                if (source == CompanySource) memberRead = true;
                else Assert.True(memberRead, "Company must prove membership before other owners are requested.");
                Queries[source] = request.RequestUri.Query;
                if (source == UnavailableSource) return new(HttpStatusCode.ServiceUnavailable);
                var measured = Signals.Where(x => x.SourceService == source && x.Code != MissingSignal)
                    .ToDictionary(x => x.Code, x => Counts[x.Code]);
                var body = new Dictionary<string, object?> {
                    ["tenantId"] = fixture.Tenant, ["companyId"] = fixture.Company,
                    ["windowStart"] = Now.AddDays(-30), ["windowEnd"] = Now, ["capturedAt"] = Now,
                    ["signals"] = measured, ["membershipId"] = source == CompanySource ? fixture.Member : null
                };
                if (source == CompanySource)
                {
                    body["availability"] = MemberAvailability;
                    body["renewal"] = Renewal;
                    body["membershipPeriods"] = new[] {
                        new { start = Now.AddDays(-30), end = Now.AddDays(-15), packageId = fixture.Packages[0] },
                        new { start = Now.AddDays(-15), end = Now, packageId = fixture.Packages[1] }
                    };
                }
                if (source == Community)
                {
                    body["availability"] = CommunityAvailability;
                    body["opportunityCounts"] = OpportunityCounts;
                }
                ChangeSource?.Invoke(source, body);
                return new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
            }
            Assert.Equal("ai-service", source);
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/internal/ai/engagement/risk/v2", request.RequestUri.AbsolutePath);
            Assert.Equal("ai.engagement.analyze", token.GetClaim("scope").Value);
            Assert.Equal(64, Assert.Single(request.Headers.GetValues("Idempotency-Key")).Length);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            Body = json.RootElement.Clone(); AiCalls++;
            var applied = Body.GetProperty("signals").EnumerateArray().Select(x => new {
                Code = x.GetProperty("code").GetString(), Value = x.GetProperty("value").GetDecimal(),
                Weight = x.GetProperty("weight").GetDecimal(), Cap = x.GetProperty("cap").GetDecimal(),
                Available = x.GetProperty("available").GetBoolean()
            }).ToArray();
            var maximum = applied.Where(x => x.Available).Sum(x => x.Weight * x.Cap);
            var earned = applied.Where(x => x.Available).Sum(x => x.Weight * Math.Min(x.Value, x.Cap));
            decimal? score = Unknown || maximum == 0 ? null : decimal.Round(earned / maximum * 100, 2);
            var result = new Dictionary<string, object?> {
                ["tenant_id"] = fixture.Tenant, ["company_id"] = fixture.Company, ["membership_id"] = fixture.Member,
                ["score"] = score, ["available_points"] = maximum,
                ["risk_level"] = score is null ? "UNKNOWN" : score >= 70 ? "LOW" : score >= 40 ? "MEDIUM" : "HIGH",
                ["explanation_summary"] = "Owner measured activities only.",
                ["calculated_at"] = Now, ["calculation_version"] = "engagement-risk-v3", ["analysis_id"] = Guid.NewGuid(), ["duplicate"] = false,
                ["contributions"] = applied.Select(x => new {
                    code = x.Code, value = x.Value, points = x.Available ? x.Weight * Math.Min(x.Value, x.Cap) : 0m,
                    available = x.Available
                }).ToArray()
            };
            ChangeAi?.Invoke(result);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(result) };
        }
    }

    [Fact]
    public async Task CompanyProvesMembershipFirstAndAllOwnerCallsAreTenantAndWindowBound()
    {
        using var f = new Fixture();
        var fact = await f.Run();
        Assert.Equal(CompanySource, f.Replies.Sources.First());
        Assert.Equal(new[] { CompanySource, Community, B2B, "iam-service", "ai-service" }.Order(), f.Replies.Sources.Order());
        Assert.Equal(f.Tenant, fact.TenantId); Assert.Equal(f.Company, fact.CompanyId); Assert.Equal(f.Member, fact.MembershipId);
        Assert.Contains("membershipId=" + f.Member.ToString("D"), f.Replies.Queries[Community]);
        Assert.DoesNotContain("membershipPackageIds=", f.Replies.Queries[Community]);
        var query = System.Web.HttpUtility.ParseQueryString(f.Replies.Queries[Community]);
        using var periods = JsonDocument.Parse(query["membershipPeriods"]!);
        Assert.Equal(f.Packages, periods.RootElement.EnumerateArray().Select(x => x.GetProperty("packageId").GetGuid()));
        Assert.Equal(Now.AddDays(-30), periods.RootElement[0].GetProperty("start").GetDateTimeOffset());
        Assert.Equal(Now, periods.RootElement[1].GetProperty("end").GetDateTimeOffset());
        Assert.Equal(30, fact.Policy!.WindowDays);
    }

    [Fact]
    public async Task RenewalMetadataIsSeparateFromActivitySignalsAndNoBillingOrPrivateCommunicationsAreRequested()
    {
        using var f = new Fixture();
        var fact = await f.Run();
        Assert.Equal(f.Replies.Renewal, fact.Renewal);
        Assert.Equal(f.Replies.Renewal.EndsAt, f.Replies.Body.GetProperty("membership_ends_at").GetDateTimeOffset());
        Assert.Equal(f.Replies.Renewal.Renewed, f.Replies.Body.GetProperty("membership_already_renewed").GetBoolean());
        var codes = f.Replies.Body.GetProperty("signals").EnumerateArray().Select(x => x.GetProperty("code").GetString()).ToArray();
        Assert.Equal(Signals.Select(x => x.Code), codes);
        var json = f.Replies.Body.GetRawText();
        Assert.DoesNotContain("renewal", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("billing", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("messages", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("meetings", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("MEMBERSHIP_ACTIVE", json);
        Assert.DoesNotContain("billing-payment-service", f.Replies.Sources);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RenewalMetadataPreservesMissingTermAndPrepaidFlag(bool renewed)
    {
        using var f = new Fixture();
        f.Replies.Renewal = new("NONE", null, renewed);
        var fact = await f.Run();
        Assert.Equal(JsonValueKind.Null, f.Replies.Body.GetProperty("membership_ends_at").ValueKind);
        Assert.Equal(renewed, f.Replies.Body.GetProperty("membership_already_renewed").GetBoolean());
        Assert.Equal(f.Replies.Renewal, fact.Renewal);
    }

    [Theory]
    [InlineData("OWNER_SIGNED_IN")]
    [InlineData("EVENTS_ATTENDED")]
    [InlineData("B2B_POSTS_PUBLISHED")]
    public async Task MissingOwnerMeasurementFailsClosedInsteadOfInventingZero(string code)
    {
        using var f = new Fixture(); f.Replies.MissingSignal = code;
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal(503, error.Status); Assert.Equal("SOURCE_CONTRACT_INVALID", error.Code); Assert.Equal(0, f.Replies.AiCalls);
    }

    [Theory]
    [InlineData("tenantId")]
    [InlineData("companyId")]
    [InlineData("windowStart")]
    [InlineData("capturedAt")]
    public async Task OwnerScopeOrFreshnessMismatchNeverReachesAi(string property)
    {
        using var f = new Fixture();
        f.Replies.ChangeSource = (source, body) => {
            if (source != Community) return;
            body[property] = property.EndsWith("Id", StringComparison.Ordinal) ? Guid.NewGuid()
                : property == "windowStart" ? Now.AddDays(-31) : Now.AddMinutes(-1);
        };
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("SOURCE_CONTRACT_INVALID", error.Code); Assert.Equal(0, f.Replies.AiCalls);
    }

    [Theory]
    [InlineData("membershipId")]
    [InlineData("renewal")]
    [InlineData("availability")]
    [InlineData("membershipPeriods")]
    public async Task InvalidMembershipProofStopsOtherSources(string property)
    {
        using var f = new Fixture();
        f.Replies.ChangeSource = (source, body) => { if (source == CompanySource) body[property] = null; };
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal(503, error.Status); Assert.Equal(new[] { CompanySource }, f.Replies.Sources); Assert.Equal(0, f.Replies.AiCalls);
    }

    [Theory]
    [InlineData("member_availability")]
    [InlineData("community_availability")]
    [InlineData("community_opportunities")]
    public async Task MissingApplicabilityContractNeverBecomesImplicitFalseOrZero(string fault)
    {
        using var f = new Fixture();
        if (fault == "member_availability") f.Replies.MemberAvailability.Remove("B2B_POSTS_PUBLISHED");
        if (fault == "community_availability") f.Replies.CommunityAvailability.Remove("EVENTS_ATTENDED");
        if (fault == "community_opportunities") f.Replies.OpportunityCounts.Remove("EVENTS_ATTENDED");
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("SOURCE_CONTRACT_INVALID", error.Code); Assert.Equal(0, f.Replies.AiCalls);
    }

    [Theory]
    [InlineData("empty_id")]
    [InlineData("period_outside_window")]
    [InlineData("period_empty_window")]
    [InlineData("period_timezone")]
    [InlineData("period_null")]
    public async Task InvalidMembershipPackageOrPeriodProofStopsOtherSources(string fault)
    {
        using var f = new Fixture();
        f.Replies.ChangeSource = (source, body) => {
            if (source != CompanySource) return;
            if (fault == "period_null") { body["membershipPeriods"] = new object?[] { null }; return; }
            body["membershipPeriods"] = new[] { new {
                start = fault == "period_outside_window" ? Now.AddDays(-31) : fault == "period_timezone" ? Now.AddDays(-30).ToOffset(TimeSpan.FromHours(7)) : Now.AddDays(-30),
                end = fault == "period_empty_window" ? Now.AddDays(-30) : Now,
                packageId = fault == "empty_id" ? Guid.Empty : f.Packages[0]
            } };
        };
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("SOURCE_CONTRACT_INVALID", error.Code); Assert.Equal(new[] { CompanySource }, f.Replies.Sources);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0.5)]
    [InlineData(1000001)]
    public async Task InvalidOpportunityCountIsRejected(decimal opportunities)
    {
        using var f = new Fixture(); f.Replies.OpportunityCounts["EVENTS_ATTENDED"] = opportunities;
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("SOURCE_CONTRACT_INVALID", error.Code); Assert.Equal(0, f.Replies.AiCalls);
    }

    [Theory]
    [InlineData("participation_exceeds_opportunities")]
    [InlineData("availability_without_opportunity")]
    [InlineData("opportunities_marked_unavailable")]
    public async Task InconsistentCommunityOpportunityEvidenceIsRejected(string fault)
    {
        using var f = new Fixture();
        if (fault == "participation_exceeds_opportunities") f.Replies.Counts["EVENTS_ATTENDED"] = 4;
        if (fault == "availability_without_opportunity")
        {
            f.Replies.Counts["EVENTS_ATTENDED"] = 0;
            f.Replies.OpportunityCounts["EVENTS_ATTENDED"] = 0;
        }
        if (fault == "opportunities_marked_unavailable") f.Replies.CommunityAvailability["EVENTS_ATTENDED"] = false;
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("SOURCE_CONTRACT_INVALID", error.Code); Assert.Equal(0, f.Replies.AiCalls);
    }

    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(2, 2, 2)]
    [InlineData(1, 9, 3)]
    public async Task CommunityMaximumReflectsActualOpportunitiesUpToPolicyCap(int participated, int opportunities, int cap)
    {
        using var f = new Fixture();
        f.Replies.Counts["EVENTS_ATTENDED"] = participated;
        f.Replies.OpportunityCounts["EVENTS_ATTENDED"] = opportunities;
        var fact = await f.Run();
        var signal = Assert.Single(f.Replies.Body.GetProperty("signals").EnumerateArray(), x => x.GetProperty("code").GetString() == "EVENTS_ATTENDED");
        Assert.Equal(cap, signal.GetProperty("cap").GetDecimal());
        Assert.Equal(70 + cap * 10, fact.Policy!.AvailablePoints);
    }

    [Fact]
    public async Task OwnerOutageNeverProducesPartialScore()
    {
        using var f = new Fixture(); f.Replies.UnavailableSource = B2B;
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("SOURCE_DEPENDENCY_UNAVAILABLE", error.Code); Assert.Equal(0, f.Replies.AiCalls);
    }

    [Fact]
    public async Task UnavailableActivitiesAreExcludedButHistoricalParticipationStillCounts()
    {
        using var f = new Fixture();
        foreach (var signal in Signals) f.Replies.Counts[signal.Code] = 0;
        f.Replies.MemberAvailability["B2B_POSTS_PUBLISHED"] = false;
        f.Replies.CommunityAvailability["EVENTS_ATTENDED"] = false;
        f.Replies.OpportunityCounts["EVENTS_ATTENDED"] = 0;
        f.Access.Disabled.Add("B2B_NETWORKING");
        f.Replies.Counts["B2B_CONNECTIONS_MADE"] = 1;
        await f.Run();
        var available = f.Replies.Body.GetProperty("signals").EnumerateArray().ToDictionary(x => x.GetProperty("code").GetString()!, x => x.GetProperty("available").GetBoolean());
        Assert.True(available["OWNER_SIGNED_IN"]);
        Assert.False(available["EVENTS_ATTENDED"]);
        Assert.False(available["B2B_POSTS_PUBLISHED"]);
        Assert.True(available["B2B_CONNECTIONS_MADE"]);
    }

    [Fact]
    public async Task UnknownWithoutNumericScoreIsPreserved()
    {
        using var f = new Fixture(); f.Replies.Unknown = true;
        foreach (var signal in Signals) f.Replies.Counts[signal.Code] = 0;
        foreach (var code in f.Replies.MemberAvailability.Keys) f.Replies.MemberAvailability[code] = false;
        var fact = await f.Run();
        Assert.Null(fact.Score); Assert.Equal("UNKNOWN", fact.RiskLevel); Assert.Equal(15, fact.Policy!.AvailablePoints);
    }

    [Theory]
    [InlineData("duplicate")]
    [InlineData("missing")]
    [InlineData("negative_points")]
    [InlineData("over_cap")]
    [InlineData("incorrect_positive_points")]
    [InlineData("different_value")]
    [InlineData("different_availability")]
    [InlineData("denominator")]
    [InlineData("null")]
    [InlineData("null_item")]
    public async Task MalformedAiContributionsCannotBePersisted(string fault)
    {
        using var f = new Fixture();
        f.Replies.ChangeAi = body => {
            var contributions = JsonSerializer.SerializeToElement(body["contributions"]).EnumerateArray()
                .Select(x => x.EnumerateObject().ToDictionary(p => p.Name, p => (object?)p.Value.Clone())).ToArray();
            if (fault == "duplicate") contributions[1]["code"] = contributions[0]["code"];
            if (fault == "negative_points") contributions[0]["points"] = -1m;
            if (fault == "over_cap") contributions[0]["points"] = 16m;
            if (fault == "incorrect_positive_points") contributions[0]["points"] = 1m;
            if (fault == "different_value") contributions[0]["value"] = 2m;
            if (fault == "different_availability") contributions[0]["available"] = false;
            if (fault == "denominator") body["available_points"] = 999m;
            body["contributions"] = fault == "null" ? null
                : fault == "null_item" ? new object?[] { null }.Concat(contributions.Skip(1)).ToArray()
                : fault == "missing" ? contributions.Skip(1).ToArray() : contributions;
        };
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("AI_CONTRACT_INVALID", error.Code);
    }

    [Theory]
    [InlineData("scope")]
    [InlineData("version")]
    [InlineData("score")]
    [InlineData("unknown_score")]
    [InlineData("incorrect_score")]
    [InlineData("incorrect_band")]
    public async Task InvalidAiResultIsRejected(string fault)
    {
        using var f = new Fixture();
        f.Replies.ChangeAi = body => {
            if (fault == "scope") body["tenant_id"] = Guid.NewGuid();
            if (fault == "version") body["calculation_version"] = "engagement-risk-v1";
            if (fault == "score") body["score"] = 101;
            if (fault == "unknown_score") { body["score"] = 0; body["risk_level"] = "UNKNOWN"; }
            if (fault == "incorrect_score") { body["score"] = 20; body["risk_level"] = "HIGH"; }
            if (fault == "incorrect_band") body["risk_level"] = "LOW";
        };
        var error = await Assert.ThrowsAsync<InsightsFailure>(f.Run);
        Assert.Equal("AI_CONTRACT_INVALID", error.Code);
    }

    [Theory]
    [InlineData("PREDICTED")]
    [InlineData("DEMO_PREDICTED")]
    public async Task MlEstimateIsSeparateFromRuleScore(string status)
    {
        using var f = new Fixture();
        f.Replies.ChangeAi = body => {
            body["risk_probability"] = .91234567m;
            body["model_version"] = "engagement-ml-test-rf";
            body["model_status"] = status;
        };
        var fact = await f.Run();
        Assert.Equal(.91234567m, fact.RiskProbability);
        Assert.Equal("engagement-ml-test-rf", fact.MlModelVersion);
        Assert.Equal(status, fact.MlStatus);
        Assert.NotEqual(91.234567m, fact.Score);
    }

    [Theory]
    [InlineData(-.1, "model", "PREDICTED")]
    [InlineData(1.1, "model", "PREDICTED")]
    [InlineData(.5, null, "PREDICTED")]
    [InlineData(.5, "model", null)]
    [InlineData(.5, "model", "RULES_ONLY")]
    [InlineData(.5, "", "PREDICTED")]
    [InlineData(.123456789, "model", "PREDICTED")]
    public async Task InvalidMlMetadataCannotReachPersistence(double probability, string? version, string? status)
    {
        using var f = new Fixture();
        f.Replies.ChangeAi = body => {
            body["risk_probability"] = (decimal)probability;
            body["model_version"] = version; body["model_status"] = status;
        };
        Assert.Equal("AI_CONTRACT_INVALID", (await Assert.ThrowsAsync<InsightsFailure>(f.Run)).Code);
    }

    [Theory]
    [InlineData("RULES_ONLY")]
    [InlineData("MODEL_UNAVAILABLE")]
    [InlineData("INSUFFICIENT_DATA")]
    public async Task MissingModelPreservesRuleScore(string status)
    {
        using var f = new Fixture();
        f.Replies.ChangeAi = body => body["model_status"] = status;
        var fact = await f.Run();
        Assert.NotNull(fact.Score); Assert.Null(fact.RiskProbability);
        Assert.Null(fact.MlModelVersion); Assert.Equal(status, fact.MlStatus);
    }
}
