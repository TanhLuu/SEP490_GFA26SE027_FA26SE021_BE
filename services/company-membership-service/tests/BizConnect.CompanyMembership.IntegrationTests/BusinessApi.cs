using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace BizConnect.CompanyMembership.IntegrationTests;

// Controlled IAM HTTP contract double. Production authentication and HTTP response validation still run.
// Ephemeral RSA-signed tokens exercise the production validator; no live IAM deployment is claimed.
public sealed class ControlledIam : HttpMessageHandler
{
    // All controlled hosts represent the same IAM signing authority, including two-host races.
    // Ephemeral test-process key only; never persisted, logged or referenced by production.
    private static readonly RSA key = RSA.Create(2048);
    public IConfiguration Configuration() => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
    {
        ["CompanyUserAuthentication:Issuer"]="https://localhost:5100", ["CompanyUserAuthentication:Audience"]="bizconnect.local",
        ["CompanyUserAuthentication:KeyId"]="iam-development-v1", ["CompanyUserAuthentication:PublicKeyPem"]=key.ExportSubjectPublicKeyInfoPem()
    }).Build();
    public sealed record Identity(Guid AccountId, bool Verified, string? Role = null, string Type = "SYSTEM", Guid? CompanyId = null, Guid? TenantId = null);
    public ConcurrentDictionary<string, Identity> Identities { get; } = new();
    public ConcurrentQueue<string> Calls { get; } = new();
    public bool Unavailable { get; set; }
    public bool InvalidScope { get; set; }
    public bool Malformed { get; set; }
    public bool Inactive { get; set; }
    public bool WrongAccount { get; set; }
    public string Add(Guid accountId, bool verified = true, string? role = null, Guid? companyId = null, string type = "SYSTEM", Guid? tenantId = null)
    {
        var now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var handle = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            SigningCredentials=new(new RsaSecurityKey(key){KeyId="iam-development-v1"},SecurityAlgorithms.RsaSha256),
            Claims=new Dictionary<string,object>{["iss"]="https://localhost:5100",["aud"]="bizconnect.local",["sub"]=accountId.ToString(),
                ["sid"]=Guid.NewGuid().ToString(),["sst"]=Guid.NewGuid().ToString(),["jti"]=Guid.NewGuid().ToString(),
                ["iat"]=now,["nbf"]=now,["exp"]=now+900,["amr"]="pwd",["mfa"]=true}
        });
        Identities[handle] = new(accountId, verified, role, type, companyId, tenantId);
        return handle;
    }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        // This controlled dependency implements REST only; exercise the permitted transport fallback.
        if (request.Content?.Headers.ContentType?.MediaType == "application/grpc") return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Version = HttpVersion.Version20 });

        Calls.Enqueue(request.RequestUri!.PathAndQuery);
        if (Unavailable) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        if (!Identities.TryGetValue(request.Headers.Authorization?.Parameter ?? "", out var identity))
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
        if (Malformed) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") });
        object body;
        if (request.RequestUri.AbsolutePath == "/api/accounts/me")
            body = new { accountId = WrongAccount ? Guid.NewGuid() : identity.AccountId, status = Inactive ? "INACTIVE" : "ACTIVE", emailVerifiedAt = identity.Verified ? DateTimeOffset.UtcNow : (DateTimeOffset?)null };
        else
        {
            var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri.Query);
            var scope = query["scopeType"].ToString();
            Guid? scopeId = query.TryGetValue("scopeId", out var rawId) && Guid.TryParse(rawId, out var id) ? id : null;
            var allowed = identity.Role == "SUPER_ADMIN" || scope == "COMPANY" && identity.Role == "BUSINESS_OWNER" && identity.CompanyId == scopeId ||
                scope == "TENANT" && identity.TenantId == scopeId && (identity.Role == "ASSOCIATION_ADMIN" || identity.Type == "CUSTOM");
            body = new { scopeType = scope, scopeId = InvalidScope ? Guid.NewGuid() : scopeId,
                roles = allowed ? new[] { new { code = identity.Role, type = identity.Type } } : Array.Empty<object>(),
                permissions = Array.Empty<string>(), mfaVerified = true };
        }
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) });
    }
}
public sealed class BusinessApi : IAsyncDisposable
{
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly WebApplicationFactory<Program> factory;
    public ControlledIam Iam { get; } = new();
    public HttpClient Client { get; }
    public IServiceProvider Services => factory.Services;
    public BusinessApi(TestDatabase database, ITargetTenantValidation? tenantValidation = null, IBillingMembershipFeeClient? billing = null, IReadOnlyDictionary<string,string>? settings = null, IMembershipInvitationDelivery? invitationDelivery = null)
    {
        using var context = database.OpenContext();
        var connection = context.Database.GetConnectionString()!;
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("PersonalData:AllowEphemeralTestKeys", "true");
            // Tests own their storage mode: a developer's user-secrets (e.g. TenantSchemas:Mode=Isolated) must not leak in.
            builder.UseSetting("TenantSchemas:Mode", "Shared");
            if (settings is not null) foreach (var x in settings) builder.UseSetting(x.Key,x.Value);
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
            builder.ConfigureLogging(logs => logs.ClearProviders());
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IPlatformMembershipQuota>();
                services.AddSingleton<IPlatformMembershipQuota>(new ControlledMembershipQuota());
                if (billing is not null)
                {
                    services.RemoveAll<IBillingMembershipFeeClient>();
                    services.AddSingleton(billing);
                }
                if (tenantValidation is not null)
                {
                    services.RemoveAll<ITargetTenantValidation>();
                    services.AddSingleton(tenantValidation);
                }
                services.RemoveAll<IDocumentStorage>(); services.AddSingleton<IDocumentStorage>(TestDocuments.Shared);
                services.RemoveAll<ICompanyOwnerLookup>(); services.AddSingleton<ICompanyOwnerLookup>(new TestOwnerLookup(Iam));
                services.RemoveAll<IMembershipInvitationDelivery>(); services.AddSingleton<IMembershipInvitationDelivery>(invitationDelivery ?? new TestInvitationDelivery());
                services.RemoveAll<IIamIdentity>();
                services.AddSingleton<IIamIdentity>(new IamHttpIdentity(new HttpClient(Iam)
                { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 262144 }, "https://localhost:5100", Iam.Configuration()));
            });
        });
        Client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost:5300") });
    }
    public async Task<string> SendAsync(HttpMethod method, string path, object? input, string? token, HttpStatusCode status)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (input is not null) request.Content = JsonContent.Create(input, options: Json);
        using var response = await Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Xunit.Assert.True(response.StatusCode == status, $"{method} {path}: expected {status}, got {response.StatusCode}: {body}");
        return body;
    }
    public async Task<T> GetAsync<T>(string path, string? token = null) =>
        JsonSerializer.Deserialize<T>(await SendAsync(HttpMethod.Get, path, null, token, HttpStatusCode.OK), Json)!;
    public async Task<T> PostAsync<T>(string path, object input, string token, HttpStatusCode status = HttpStatusCode.OK) =>
        JsonSerializer.Deserialize<T>(await SendAsync(HttpMethod.Post, path, input, token, status), Json)!;
    public async Task<string> SendDocumentAsync(HttpMethod method, string path, object input, string token, HttpStatusCode status)
    {
        var fields = JsonSerializer.SerializeToElement(input, Json);
        using var form = new MultipartFormDataContent();
        foreach (var field in new[] { "version", "documentType", "applicationRequirementId" })
            if (fields.TryGetProperty(field, out var value) && value.ValueKind != JsonValueKind.Null)
                form.Add(new StringContent(value.ToString()), field);
        var bytes = new ByteArrayContent("%PDF-1.7\ncontrolled uploaded evidence"u8.ToArray()); bytes.Headers.ContentType = new("application/pdf");
        form.Add(bytes, "file", fields.GetProperty("fileName").GetString()!);
        using var request = new HttpRequestMessage(method, path + "/upload") { Content = form };
        request.Headers.Authorization = new("Bearer", token);
        using var response = await Client.SendAsync(request); var body = await response.Content.ReadAsStringAsync();
        Xunit.Assert.True(response.StatusCode == status, $"{method} {path}: expected {status}, got {response.StatusCode}: {body}"); return body;
    }
    public async Task<T> PostDocumentAsync<T>(string path, object input, string token, HttpStatusCode status = HttpStatusCode.Created) =>
        JsonSerializer.Deserialize<T>(await SendDocumentAsync(HttpMethod.Post, path, input, token, status), Json)!;
    public async Task<RegistrationView> LegalAsync(RegistrationView view, string token)
    {
        await PostDocumentAsync<BusinessRegistrationDocument>("/api/business-registrations/" + view.Registration.RegistrationId + "/documents",
            new { version = view.Registration.Version, documentType = "BUSINESS_REGISTRATION_CERTIFICATE", fileName = "legal.pdf" }, token);
        return await GetAsync<RegistrationView>("/api/business-registrations/" + view.Registration.RegistrationId, token);
    }
    public ValueTask DisposeAsync() { Client.Dispose(); return factory.DisposeAsync(); }
}

public sealed class ControlledMembershipQuota : IPlatformMembershipQuota
{
    public decimal? Limit { get; set; }
    public Task<decimal?> LimitAsync(Guid tenant, CancellationToken ct) => Task.FromResult(Limit);
}
