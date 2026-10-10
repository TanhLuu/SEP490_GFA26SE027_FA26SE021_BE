using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using BizConnect.CommunityEvent.API.Integration;
using BizConnect.CommunityEvent.Application.EventPlanning;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Domain.Events;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class LiveIntegrationBoundaryTests
{
    [Fact]
    public async Task RealRsaVerifierLiveAuthorityAndRevocationIgnoreTokenAndHeaderSpoofing()
    {
        await using var host = new ContentTestHost();
        using var admin = await host.InitializeAsync();
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(host.Categories)).StatusCode);
        foreach (var kind in new[] { "HS256", "key", "issuer" })
        {
            using var untrusted = host.CreateClient();
            var calls = host.Iam.Calls;
            untrusted.DefaultRequestHeaders.Authorization = new("Bearer", host.Iam.Token([new("sub", host.Account.ToString())],
                issuer: kind == "issuer" ? "wrong" : "content-tests", wrongKey: kind == "key", hmac: kind == "HS256"));
            Assert.Equal(HttpStatusCode.Unauthorized, (await untrusted.GetAsync("/api/system/info")).StatusCode);
            Assert.Equal(calls, host.Iam.Calls);
        }

        using var staff = host.Client("CUSTOM", scope: "TENANT", permission: true);
        Assert.Equal(HttpStatusCode.OK, (await staff.GetAsync(host.Categories)).StatusCode);
        using var noPermission = host.Client("CUSTOM", scope: "TENANT");
        noPermission.DefaultRequestHeaders.Add("X-Role", "ASSOCIATION_ADMIN");
        noPermission.DefaultRequestHeaders.Add("X-Tenant-Id", host.Tenant.ToString());
        noPermission.DefaultRequestHeaders.Add("X-Permissions", "COMMUNITY_CONTENT_READ");
        noPermission.DefaultRequestHeaders.Authorization = new("Bearer", host.Iam.Token(
            [new("sub", host.Account.ToString()), new("role", "CUSTOM"), new("scope_type", "TENANT"), new("tenant_id", host.Tenant.ToString())],
            injected: [new("role", "ASSOCIATION_ADMIN"), new("permission", "COMMUNITY_CONTENT_READ"), new("tenant_id", host.Tenant.ToString())]));
        Assert.Equal(HttpStatusCode.Forbidden, (await noPermission.GetAsync(host.Categories)).StatusCode);
        host.Iam.RemoveAdminPermission = true;
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(host.Categories)).StatusCode);
        host.Iam.RemoveAdminPermission = false;
        host.Iam.Revoked = true;
        Assert.Equal(HttpStatusCode.Unauthorized, (await admin.GetAsync(host.Categories)).StatusCode);
        host.Iam.Revoked = false; host.Iam.Unavailable = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await admin.GetAsync(host.Categories)).StatusCode);
    }

    [Theory]
    [InlineData("success", 200)]
    [InlineData("outage", 503)]
    public async Task RealPrivateAiClientSignsAndPreservesHeadersWithoutAutomaticEventCreation(string mode, int expected)
    {
        using var rsa = RSA.Create(2048);
        await using var host = new ContentTestHost();
        using var identity = await host.InitializeAsync();
        var handler = new Callback(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/internal/ai/events/plan", request.RequestUri!.AbsolutePath);
            Assert.Equal("planning-chain", request.Headers.GetValues("X-Correlation-Id").Single());
            Assert.Equal("planning-request", request.Headers.GetValues("Idempotency-Key").Single());
            var key = new RsaSecurityKey(rsa.ExportParameters(false)) { KeyId = "community-test" };
            var principal = new JwtSecurityTokenHandler().ValidateToken(request.Headers.Authorization!.Parameter, new()
            {
                ValidIssuer = "service-tests", ValidAudience = "ai-tests", IssuerSigningKey = key, ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ValidateIssuer = true, ValidateAudience = true, ValidateLifetime = true, ValidateIssuerSigningKey = true, NameClaimType = "sub",
                ClockSkew = TimeSpan.Zero
            }, out var token);
            Assert.Equal("community-event-service", ((JwtSecurityToken)token).Subject);
            Assert.Equal("community-event-service", principal.FindFirst("service")!.Value);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal(host.Tenant, body.RootElement.GetProperty("tenant_id").GetGuid());
            Assert.Equal("Goal", body.RootElement.GetProperty("objective").GetString());
            if (mode == "timeout") throw new TaskCanceledException();
            if (mode == "outage") return new HttpResponseMessage(HttpStatusCode.BadGateway);
            if (mode == "auth") return new HttpResponseMessage(HttpStatusCode.Unauthorized);
            if (mode == "bad") return Json(new { proposal = new { title = "untrusted" } });
            return Json(new
            {
                execution_id = Guid.NewGuid(), status = "SUCCEEDED", duplicate = mode == "replay", prompt_key = "event.planning", prompt_version = "v1",
                advisory = true, human_review_required = true,
                proposal = new
                {
                    title = "Proposal", summary = "Description", recommended_topics = new[] { "Topic" },
                    agenda = new[] { new { title = "Agenda", description = "Discussion", duration_minutes = 30 } },
                    target_audience = new[] { new { segment = "Members", reason = "Relevant" } },
                    planning_checklist = new[] { "Checklist" }, risks = new[] { "Risk" }, rationale = "Reason"
                }
            });
        });
        await using var factory = host.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("AiPlanning:BaseUrl", "https://ai.test/");
            builder.UseSetting("AiPlanning:AllowedAuthority", "ai.test");
            builder.UseSetting("AiServiceAuthentication:Issuer", "service-tests");
            builder.UseSetting("AiServiceAuthentication:Audience", "ai-tests");
            builder.UseSetting("AiServiceAuthentication:KeyId", "community-test");
            builder.UseSetting("AiServiceAuthentication:PrivateKeyPem", rsa.ExportPkcs8PrivateKeyPem());
            builder.ConfigureServices(services => services.AddHttpClient<AiEventPlanningClient>().ConfigurePrimaryHttpMessageHandler(() => handler));
        });
        using var client = factory.CreateClient(); client.DefaultRequestHeaders.Authorization = identity.DefaultRequestHeaders.Authorization;
        client.DefaultRequestHeaders.Add("X-Correlation-Id", "planning-chain");
        client.DefaultRequestHeaders.Add("Idempotency-Key", "planning-request");
        var route = $"/api/tenants/{host.Tenant}/event-planning";
        var response = await client.PostAsJsonAsync(route + "/proposals", new EventPlanningRequest("Goal"));
        Assert.Equal(expected, (int)response.StatusCode);
        Assert.Equal(1, handler.Calls);
        await using var db = host.NewDb();
        Assert.Empty(await db.Events.ToListAsync());
        if (mode == "success")
        {
            var proposal = (await response.Content.ReadFromJsonAsync<EventPlanProposal>())!;
            Assert.Equal("Proposal", proposal.Title);
            var starts = DateTimeOffset.UtcNow.AddDays(2);
            host.Quota.Limit = 0;
            var blocked = await client.PostAsJsonAsync(route + "/confirm", new ConfirmEventPlanProposalRequest(new("Reviewed", starts, starts.AddHours(1), "PUBLIC")));
            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            Assert.Contains("EVENT_QUOTA_EXCEEDED", await blocked.Content.ReadAsStringAsync());
            Assert.Empty(await db.Events.ToListAsync());
            host.Quota.Limit = 1;
            response = await client.PostAsJsonAsync(route + "/confirm", new ConfirmEventPlanProposalRequest(new("Reviewed", starts, starts.AddHours(1), "PUBLIC")));
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal("DRAFT", (await response.Content.ReadFromJsonAsync<EventDto>())!.Status);
            Assert.Single(await db.Events.ToListAsync());
        }
    }
    private static HttpResponseMessage Json(object body) => new(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
    private sealed class Callback(Func<HttpRequestMessage, Task<HttpResponseMessage>> callback) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Content?.Headers.ContentType?.MediaType == "application/grpc")
            {
                var unavailable = new HttpResponseMessage(HttpStatusCode.OK) { Version = HttpVersion.Version20, Content = new ByteArrayContent([]) };
                unavailable.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/grpc");
                unavailable.Headers.Add("grpc-status", "12");
                return Task.FromResult(unavailable);
            }
            Calls++; return callback(request);
        }
    }
}
