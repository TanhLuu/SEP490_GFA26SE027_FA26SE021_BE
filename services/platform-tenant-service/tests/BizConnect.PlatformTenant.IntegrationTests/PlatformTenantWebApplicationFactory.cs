using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Net;
using System.Text.Json;
using BizConnect.PlatformTenant.API.Authentication;
using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class PlatformTenantWebApplicationFactory(bool useRelationalDatabase = false, IInterceptor? databaseInterceptor = null)
    : WebApplicationFactory<Program>
{
    public const string Issuer = "BizConnect.IAM.Tests";
    public const string Audience = "BizConnect.PlatformTenant.Tests";

    private readonly RSA TestRsa = RSA.Create(2048);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, TestIdentity> _identities = new();
    private sealed record TestIdentity(Guid Account, string Role, Guid? Tenant, IReadOnlyCollection<string> Permissions);
    private SqliteConnection? _sqliteConnection;
    private PostgreSqlTestDatabase? _postgreSqlDatabase;
    private readonly bool _usePostgreSql = PostgreSqlTestScope.Enabled;

    public bool IamUnavailable { get; set; }
    public Action<IWebHostBuilder>? ConfigureIntegration { get; set; }
    public void RevokeClient(HttpClient client)
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(client.DefaultRequestHeaders.Authorization!.Parameter);
        _identities.TryRemove(token.Id, out _);
    }
    public AdjustableTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public FakeIamTenantAccessService IamTenantAccess { get; } = new();

    public HttpClient CreateAuthenticatedClient(
        bool superAdmin = false,
        Guid? accountId = null,
        Guid? tenantId = null,
        string? role = null,
        IReadOnlyCollection<string>? permissions = null, IReadOnlyCollection<Claim>? extraClaims = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateAccessToken(superAdmin, accountId, tenantId, role, permissions, extraClaims));
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ConfigureIntegration?.Invoke(builder);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.UseEnvironment("Testing");
        builder.UseSetting(
            "ConnectionStrings:DefaultConnection",
            "Host=127.0.0.1;Port=1;Database=platform_tenant_db;Username=test;Password=test;Timeout=1");
        // Background AI entitlement sync would reach out to whatever AI endpoint a
        // test configures; tests drive sync explicitly instead.
        builder.UseSetting("AiEntitlement:AutoSyncEnabled", "false");
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        builder.UseSetting("Jwt:KeyId", "iam-tests");
        builder.UseSetting("Jwt:PublicKeyPem", TestRsa.ExportSubjectPublicKeyInfoPem());
        builder.UseSetting("Jwt:IamBaseUrl", "https://iam.tests/");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient<IamUserClient>().ConfigurePrimaryHttpMessageHandler(() => new TestIamHandler(_identities, () => IamUnavailable));
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IIamTenantAccessService>();
            services.AddSingleton<IIamTenantAccessService>(IamTenantAccess);
            services.RemoveAll<BizConnect.PlatformTenant.Application.Integration.ISubscriptionInvoiceCancellation>();
            services.AddSingleton<BizConnect.PlatformTenant.Application.Integration.ISubscriptionInvoiceCancellation>(new ConfirmedTestCancellation());
        });

        if (useRelationalDatabase)
        {
            if (_usePostgreSql)
                _postgreSqlDatabase = new PostgreSqlTestDatabase();
            else
            {
                _sqliteConnection = new SqliteConnection("Data Source=:memory:");
                _sqliteConnection.Open();
            }

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<PlatformTenantDbContext>();
                services.RemoveAll<DbContextOptions<PlatformTenantDbContext>>();
                var optionConfigurations = services
                    .Where(descriptor => descriptor.ServiceType.IsGenericType
                        && descriptor.ServiceType.GetGenericTypeDefinition().Name
                            == "IDbContextOptionsConfiguration`1"
                        && descriptor.ServiceType.GenericTypeArguments[0]
                            == typeof(PlatformTenantDbContext))
                    .ToArray();
                foreach (var descriptor in optionConfigurations)
                {
                    services.Remove(descriptor);
                }

                services.AddDbContext<PlatformTenantDbContext>(options =>
                {
                    if (_postgreSqlDatabase is not null)
                        options.UseNpgsql(_postgreSqlDatabase.ConnectionString);
                    else
                        options.UseSqlite(_sqliteConnection!);
                    if (databaseInterceptor is not null)
                    {
                        options.AddInterceptors(databaseInterceptor);
                    }
                });

                if (!_usePostgreSql)
                {
                    using var provider = services.BuildServiceProvider();
                    using var scope = provider.CreateScope();
                    scope.ServiceProvider
                        .GetRequiredService<PlatformTenantDbContext>()
                        .Database
                        .EnsureCreated();
                }
            });
        }
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _sqliteConnection?.Dispose();
            _postgreSqlDatabase?.Dispose();
        }
    }

    // Billing is an external boundary in these API tests; no test server calls a real merchant.
    private sealed class ConfirmedTestCancellation : BizConnect.PlatformTenant.Application.Integration.ISubscriptionInvoiceCancellation
    {
        public Task CancelAsync(BizConnect.PlatformTenant.Application.Integration.PlatformSubscriptionInvoiceRequested source, string reason, CancellationToken ct) => Task.CompletedTask;
    }
    private string CreateAccessToken(bool superAdmin, Guid? accountId, Guid? tenantId, string? role, IReadOnlyCollection<string>? permissions, IReadOnlyCollection<Claim>? extraClaims)
    {
        var account = accountId ?? Guid.NewGuid();
        var jti = Guid.NewGuid().ToString();
        _identities[jti] = new(account, superAdmin ? "SUPER_ADMIN" : role ?? "APPLICANT", tenantId, permissions ?? (role == "ASSOCIATION_ADMIN" ? typeof(BizConnect.PlatformTenant.Application.Tenants.TenantPermissions).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).ToArray() : []));
        var now = DateTimeOffset.UtcNow;
        var claims = new List<Claim> { new("sub", account.ToString()), new("sid", Guid.NewGuid().ToString()),
            new("sst", Guid.NewGuid().ToString()), new("jti", jti), new("iat", now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new("amr", "pwd"), new("mfa", "true", ClaimValueTypes.Boolean) };
        if (extraClaims is not null) claims.AddRange(extraClaims);
        var credentials = new SigningCredentials(new RsaSecurityKey(TestRsa) { KeyId = "iam-tests" }, SecurityAlgorithms.RsaSha256);
        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(Issuer, Audience, claims, now.UtcDateTime, now.AddMinutes(5).UtcDateTime, credentials));
    }
    private sealed class TestIamHandler(System.Collections.Concurrent.ConcurrentDictionary<string, TestIdentity> identities, Func<bool> unavailable) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (unavailable()) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var token = new JwtSecurityTokenHandler().ReadJwtToken(request.Headers.Authorization!.Parameter!);
            if (!identities.TryGetValue(token.Id, out var user)) return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            object data;
            if (request.RequestUri!.AbsolutePath == "/api/accounts/me")
                data = new { accountId = user.Account, status = "ACTIVE", emailVerifiedAt = DateTimeOffset.UtcNow };
            else
            {
                var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(request.RequestUri.Query);
                var type = query["scopeType"].ToString();
                Guid? scope = query.TryGetValue("scopeId", out var scopeText) && Guid.TryParse(scopeText.ToString(), out var selected) ? selected : null;
                var allowed = type == "PLATFORM" ? user.Role == "SUPER_ADMIN" : user.Tenant == scope;
                var roles = allowed && user.Role != "APPLICANT" ? new[] { new { code = user.Role, type = user.Role is "SUPER_ADMIN" or "ASSOCIATION_ADMIN" ? "SYSTEM" : "CUSTOM" } } : [];
                data = new { scopeType = type, scopeId = scope, roles, permissions = allowed ? user.Permissions : [], mfaVerified = true };
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(JsonSerializer.Serialize(data), System.Text.Encoding.UTF8, "application/json") });
        }
    }
}

public sealed class FakeIamTenantAccessService : IIamTenantAccessService
{
    private readonly object _lock = new();
    private readonly HashSet<Guid> _preparedCommands = [];
    private readonly HashSet<Guid> _activatedCommands = [];

    public bool Available { get; set; } = true;

    public string? RejectionCode { get; set; }

    public int PrepareCallCount { get; private set; }

    public int ActivateCallCount { get; private set; }

    public Task PrepareAssociationAdminAccessAsync(
        Guid commandId,
        Guid accountId,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        EnsureAvailable();
        lock (_lock)
        {
            if (_preparedCommands.Add(commandId))
            {
                PrepareCallCount++;
            }
        }

        return Task.CompletedTask;
    }

    public Task ActivateAssociationAdminAccessAsync(
        Guid commandId,
        Guid accountId,
        Guid tenantId,
        CancellationToken cancellationToken)
    {
        EnsureAvailable();
        lock (_lock)
        {
            if (_activatedCommands.Add(commandId))
            {
                ActivateCallCount++;
            }
        }

        return Task.CompletedTask;
    }

    private void EnsureAvailable()
    {
        if (!Available)
        {
            throw new ServiceUnavailableException("Test IAM is unavailable.");
        }

        if (RejectionCode is not null)
        {
            throw new IamCommandRejectedException(RejectionCode);
        }
    }
}

public sealed class AdjustableTimeProvider(DateTimeOffset utcNow) : TimeProvider
{
    private DateTimeOffset _utcNow = utcNow.ToUniversalTime();

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public void SetUtcNow(DateTimeOffset utcNow)
    {
        _utcNow = utcNow.ToUniversalTime();
    }
}
