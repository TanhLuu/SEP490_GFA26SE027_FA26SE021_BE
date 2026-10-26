using System.Net;
using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Infrastructure.Identity;
using Xunit;
namespace BizConnect.CompanyMembership.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class AuthorizationTests(PostgreSqlFixture fixture)
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task TrustedIamResponses_EnforceActorScopeAndVerifiedEmail_IgnoreSpoofedHeaders()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        var companyId = Guid.NewGuid(); var otherId = Guid.NewGuid();
        await using (var db = database.OpenContext())
        {
            foreach (var (id, tax) in new[] { (companyId, "auth-a"), (otherId, "auth-b") })
                db.Add(new Company { CompanyId = id, TaxId = tax, LegalName = "Legal", DisplayName = "Profile", Status = CompanyStatus.ACTIVE, VerifiedAt = DateTimeOffset.UtcNow, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        await using var api = new BusinessApi(database);
        var path = "/api/companies/" + companyId;
        var admin = api.Iam.Add(Guid.NewGuid(), role: "SUPER_ADMIN");
        var owner = api.Iam.Add(Guid.NewGuid(), role: "BUSINESS_OWNER", companyId: companyId);
        var aa = api.Iam.Add(Guid.NewGuid(), role: "ASSOCIATION_ADMIN");
        var custom = api.Iam.Add(Guid.NewGuid(), role: "SUPER_ADMIN", type: "CUSTOM");
        var applicant = api.Iam.Add(Guid.NewGuid());
        var unverified = api.Iam.Add(Guid.NewGuid(), verified: false);
        api.Client.DefaultRequestHeaders.Add("X-Role", "SUPER_ADMIN");
        api.Client.DefaultRequestHeaders.Add("X-Account-Id", Guid.NewGuid().ToString());
        api.Client.DefaultRequestHeaders.Add("X-Company-Id", companyId.ToString());
        api.Client.DefaultRequestHeaders.Add("X-User-Id", Guid.NewGuid().ToString());
        api.Client.DefaultRequestHeaders.Add("X-Tenant-Id", Guid.NewGuid().ToString());
        api.Client.DefaultRequestHeaders.Add("X-Service", "trusted-looking-service");
        api.Client.DefaultRequestHeaders.Add("X-Permission", "forged.administration");
        api.Client.DefaultRequestHeaders.Add("X-Is-Member", "true");
        api.Client.DefaultRequestHeaders.Add("X-Connected", "true");
        await api.SendAsync(HttpMethod.Post, "/api/business-registrations", new { taxId = "anon", legalName = "x", displayName = "x" }, null, HttpStatusCode.Unauthorized);
        await api.SendAsync(HttpMethod.Post, "/api/business-registrations", new { taxId = "invalid", legalName = "x", displayName = "x" }, "controlled-invalid", HttpStatusCode.Unauthorized);
        // A complete, valid body: the unverified-email refusal is checked after model validation.
        await api.SendAsync(HttpMethod.Post, "/api/business-registrations", new { taxId = "0123456789", legalName = "Legal x", displayName = "Display x", email = "business@example.test", phone = "0901234567", address = "Registered address", foundedDate = "2019-01-01", description = "Business introduction" }, unverified, HttpStatusCode.Forbidden);
        await api.GetAsync<RegistrationPage>("/api/admin/business-registrations", admin);
        foreach (var token in new[] { owner, aa, custom, applicant })
        {
            await api.SendAsync(HttpMethod.Get, "/api/admin/business-registrations", null, token, HttpStatusCode.Forbidden);
            await api.SendAsync(HttpMethod.Post, "/api/admin/business-registrations/" + Guid.NewGuid() + "/start-review", new { version = 0 }, token, HttpStatusCode.Forbidden);
        }
        await api.GetAsync<OwnerProfile>(path, owner);
        await api.SendAsync(HttpMethod.Put,path,new {version=0,description=new string('x',4001)},owner,HttpStatusCode.BadRequest);
        var beforeInvalid = api.Iam.Calls.Count;
        await api.SendAsync(HttpMethod.Get, path, null, owner[..^4]+"AAAA", HttpStatusCode.Unauthorized);
        Assert.Equal(beforeInvalid,api.Iam.Calls.Count); // Local invalid signature never reaches IAM.
        api.Iam.Inactive=true;
        await api.SendAsync(HttpMethod.Get,path,null,owner,HttpStatusCode.Unauthorized);
        api.Iam.Inactive=false;api.Iam.WrongAccount=true;
        await api.SendAsync(HttpMethod.Get,path,null,owner,HttpStatusCode.Unauthorized);
        api.Iam.WrongAccount=false;
        var revoked=api.Iam.Add(Guid.NewGuid(),role:"BUSINESS_OWNER",companyId:companyId);
        await api.GetAsync<OwnerProfile>(path,revoked);
        api.Iam.Identities.TryRemove(revoked,out _);
        await api.SendAsync(HttpMethod.Get,path,null,revoked,HttpStatusCode.Unauthorized); // Live revocation, no authority cache.
        await api.SendAsync(HttpMethod.Get, "/api/companies/" + otherId, null, owner, HttpStatusCode.Forbidden);
        foreach (var token in new[] { admin, aa, custom, applicant })
            // A complete, valid profile: the ownership refusal is decided after model validation.
            await api.SendAsync(HttpMethod.Put, path, new { version = 0, description = "Business introduction" }, token, HttpStatusCode.Forbidden);
        Assert.Contains(api.Iam.Calls, c => c == "/api/accounts/me/permissions?scopeType=COMPANY&scopeId=" + companyId);
        Assert.Contains(api.Iam.Calls, c => c == "/api/accounts/me/permissions?scopeType=PLATFORM");
        api.Iam.InvalidScope = true;
        await api.SendAsync(HttpMethod.Get, path, null, owner, HttpStatusCode.ServiceUnavailable);
        api.Iam.InvalidScope = false; api.Iam.Malformed = true;
        await api.SendAsync(HttpMethod.Get, path, null, owner, HttpStatusCode.ServiceUnavailable);
        api.Iam.Malformed = false; api.Iam.Unavailable = true;
        var response = await api.SendAsync(HttpMethod.Get, path, null, owner, HttpStatusCode.ServiceUnavailable);
        Assert.DoesNotContain(owner, response);
        Assert.DoesNotContain("password", response, StringComparison.OrdinalIgnoreCase);
        // Public liveness must remain independent of unavailable IAM and PostgreSQL readiness.
        Assert.Equal("Healthy", await api.SendAsync(HttpMethod.Get, "/health", null, null, HttpStatusCode.OK));
        var calls = api.Iam.Calls.Count;
        Assert.Equal("Healthy", await api.SendAsync(HttpMethod.Get, "/health", null, owner, HttpStatusCode.OK));
        Assert.Equal(calls, api.Iam.Calls.Count);
        var errorContext=new Microsoft.AspNetCore.Http.DefaultHttpContext { RequestServices=api.Services };
        errorContext.Response.Body=new MemoryStream();
        await new BizConnect.CompanyMembership.API.Security.BusinessErrors().TryHandleAsync(errorContext,
            new Microsoft.AspNetCore.Http.BadHttpRequestException("Sensitive request diagnostics",413),default);
        Assert.Equal(413,errorContext.Response.StatusCode);
        errorContext.Response.Body.Position=0;
        var safeError=await new StreamReader(errorContext.Response.Body).ReadToEndAsync();
        Assert.Contains("REQUEST_TOO_LARGE",safeError);Assert.DoesNotContain("Sensitive request diagnostics",safeError);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Adapter_DeniesUnapprovedDestination_RedirectsAndMalformedEvidence()
    {
        using var fake = new ControlledIam();
        var token = fake.Add(Guid.NewGuid());
        using (var unsupported = new IamHttpIdentity(new HttpClient(fake, false), "https://unapproved.example", fake.Configuration()))
        {
            Assert.Equal(503, (await Assert.ThrowsAsync<BusinessException>(() => unsupported.AccountAsync(token, default))).Status);
            Assert.Empty(fake.Calls);
        }
        using var adapter = new IamHttpIdentity(new HttpClient(fake, false), "https://localhost:5100", fake.Configuration());
        var account = await adapter.AccountAsync(token, default); Assert.True(account.EmailVerified);
        fake.Malformed = true;
        Assert.Equal("IAM_INVALID_RESPONSE", (await Assert.ThrowsAsync<BusinessException>(() => adapter.AccountAsync(token, default))).Code);
        using var failed = new IamHttpIdentity(new HttpClient(new ErrorResponse()), "https://localhost:5100", fake.Configuration());
        var error = await Assert.ThrowsAsync<BusinessException>(() => failed.AccountAsync(token, default));
        Assert.Equal(503, error.Status); Assert.DoesNotContain("private provider message", error.Message);
    }
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Swagger_DocumentsImplementedBusinessRoutes_AndScopedBearerSecurity()
    {
        await using var database = await fixture.CreateDatabaseAsync();
        await using var api = new BusinessApi(database);
        using var swagger = JsonDocument.Parse(await api.SendAsync(HttpMethod.Get, "/swagger/v1/swagger.json", null, null, HttpStatusCode.OK));
        var paths = swagger.RootElement.GetProperty("paths");
        Assert.True(paths.EnumerateObject().Count() > 69);
        // Membership contacts were removed with the MembershipContact table (16/10); the remaining lifecycle routes stay documented.
        foreach (var feature in new[] { "/membership-promotions", "/suspend", "/restore", "/leave", "/cancel" })
            Assert.Contains(paths.EnumerateObject(), p => p.Name.Contains(feature, StringComparison.Ordinal));
        foreach (var path in paths.EnumerateObject())
        {
            // Payments stay in Billing. The only exception is Billing's own read-only company check (BillingActivityAuthentication).
            if (path.Name != "/api/internal/payments/companies/{id}/activity")
                foreach (var deferred in new[] { "/payments", "/invoices", "/webhook" })
                    Assert.DoesNotContain(deferred, path.Name, StringComparison.OrdinalIgnoreCase);
            Assert.False(path.Name.Contains("membership-applications", StringComparison.Ordinal) &&
                path.Name.EndsWith("/withdraw", StringComparison.Ordinal));
            Assert.DoesNotContain("outbox", path.Name, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("inbox", path.Name, StringComparison.OrdinalIgnoreCase);
        }
        Assert.DoesNotContain(paths.EnumerateObject(), p => p.Name.EndsWith("/expire", StringComparison.Ordinal));
        // Verified values change only through platform-reviewed verification cases; every such route requires a bearer token.
        foreach (var (route, method) in new[] { ("/api/companies/{companyId}/change-requests", "post"),
            ("/api/companies/{companyId}/verification-cases/{caseId}/submit", "post"), ("/api/admin/verification-cases", "get"),
            ("/api/admin/companies/{companyId}/reverification", "post") })
            Assert.True(paths.GetProperty(route).GetProperty(method).TryGetProperty("security", out _), route);
        Assert.True(paths.GetProperty("/api/business-registrations").GetProperty("post").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/api/companies/{companyId}/public-profile").GetProperty("get").TryGetProperty("security", out _));
    }
    private sealed class ErrorResponse : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("private provider message") });
    }
}
