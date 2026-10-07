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
    [InlineData("HS256")]
    [InlineData("key")]
    [InlineData("issuer")]
    public async Task UntrustedTokensAreRejectedBeforeIamHttp(string kind)
    {
        await using var host = new ContentTestHost();
        using var client = await host.InitializeAsync();
        var calls = host.Iam.Calls;
        client.DefaultRequestHeaders.Authorization = new("Bearer", host.Iam.Token([new("sub", host.Account.ToString())],
            issuer: kind == "issuer" ? "wrong" : "content-tests", wrongKey: kind == "key", hmac: kind == "HS256"));
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/system/info")).StatusCode);
        Assert.Equal(calls, host.Iam.Calls);
    }

    [Theory]
    [InlineData("ACTIVE", false, false, false, 200)]
    [InlineData("SUSPENDED", false, false, false, 403)]
    [InlineData("ACTIVE", true, false, false, 403)]
    [InlineData("ACTIVE", false, true, false, 503)]
    [InlineData("ACTIVE", false, false, true, 503)]
    public async Task RealCompanyHttpAdapterGuardsMembersOnlyRegistration(string status, bool otherTenant, bool otherCompany, bool outage, int expected)
    {
        await using var host = new ContentTestHost(useMembershipFake: false);
        using var identity = await host.InitializeAsync();
        var membership = Guid.NewGuid();
        var handler = new Callback(async request =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.False(string.IsNullOrEmpty(request.Headers.GetValues("X-Correlation-Id").Single()));
            if (outage) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            if (request.RequestUri!.AbsolutePath == $"/api/companies/{host.Company:D}")
                return Json(new { company = new { companyId = host.Company, status = "ACTIVE" } });
            Assert.Equal($"/api/companies/{host.Company:D}/memberships", request.RequestUri.AbsolutePath);
            await Task.CompletedTask;
            return Json(new
            {
                page = 1, pageSize = 100, total = 1,
                items = new[] { new { membershipId = membership, tenantId = otherTenant ? Guid.NewGuid() : host.Tenant,
                    companyId = otherCompany ? Guid.NewGuid() : host.Company, tierId = Guid.NewGuid(), status } }
            });
        });
        await using var factory = host.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("CompanyMembership:BaseUrl", "https://company.test/");
            builder.UseSetting("CompanyMembership:AllowedAuthority", "company.test");
            builder.ConfigureServices(services => services.AddHttpClient<CompanyMembershipClient>().ConfigurePrimaryHttpMessageHandler(() => handler));
        });
        using var admin = factory.CreateClient(); admin.DefaultRequestHeaders.Authorization = identity.DefaultRequestHeaders.Authorization;
        var starts = DateTimeOffset.UtcNow.AddDays(1);
        var route = $"/api/tenants/{host.Tenant}/events";
        var response = await admin.PostAsJsonAsync(route, new EventConfiguration("Meeting", starts, starts.AddHours(2), "MEMBERS_ONLY"));
        var e = (await response.Content.ReadFromJsonAsync<EventDto>())!;
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        foreach (var operation in new[] { "publish", "open" })
        {
            response = await admin.PostAsJsonAsync($"{route}/{e.EventId}/{operation}", new EventVersionRequest(e.Version));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            e = (await response.Content.ReadFromJsonAsync<EventDto>())!;
        }
        using var ownerIdentity = host.Client("BUSINESS_OWNER");
        using var owner = factory.CreateClient(); owner.DefaultRequestHeaders.Authorization = ownerIdentity.DefaultRequestHeaders.Authorization;
        response = await owner.PostAsync($"{route}/{e.EventId}/registrations", null);
        Assert.Equal(expected, (int)response.StatusCode);
        if (expected == 200)
        {
            var registration = (await response.Content.ReadFromJsonAsync<EventRegistrationDto>())!;
            Assert.Equal(membership, registration.MembershipId);
        }
        await using var db = host.NewDb();
        Assert.Equal(expected == 200 ? 1 : 0, await db.EventRegistrations.CountAsync());
    }

    [Theory]
    [InlineData("success", 200)]
    [InlineData("replay", 409)]
    [InlineData("bad", 503)]
    [InlineData("outage", 503)]
    [InlineData("timeout", 503)]
    [InlineData("auth", 503)]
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
        { Calls++; return callback(request); }
    }
}
