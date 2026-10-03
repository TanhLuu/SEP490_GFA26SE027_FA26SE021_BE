using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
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

public sealed class PlatformTenantWebApplicationFactory(bool useRelationalDatabase = false, IInterceptor? databaseInterceptor = null,
    ITenantIdentityGenerator? tenantIdentityGenerator = null)
    : WebApplicationFactory<Program>
{
    public const string Issuer = "BizConnect.IAM.Tests";
    public const string Audience = "BizConnect.PlatformTenant.Tests";
    public const string SigningKey = "integration-test-signing-key-with-at-least-32-bytes";

    private SqliteConnection? _sqliteConnection;
    private PostgreSqlTestDatabase? _postgreSqlDatabase;
    private readonly bool _usePostgreSql = PostgreSqlTestScope.Enabled;

    public AdjustableTimeProvider Clock { get; } = new(DateTimeOffset.UtcNow);

    public FakeIamTenantAccessService IamTenantAccess { get; } = new();

    public FakeIamAccountService IamAccount { get; } = new();

    public HttpClient CreateAuthenticatedClient(
        bool superAdmin = false,
        Guid? accountId = null,
        Guid? tenantId = null,
        string? role = null,
        IReadOnlyCollection<string>? permissions = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateAccessToken(superAdmin, accountId, tenantId, role, permissions));
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.UseEnvironment("Testing");
        builder.UseSetting(
            "ConnectionStrings:DefaultConnection",
            "Host=127.0.0.1;Port=1;Database=platform_tenant_db;Username=test;Password=test;Timeout=1");
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IIamTenantAccessService>();
            services.AddSingleton<IIamTenantAccessService>(IamTenantAccess);
            services.RemoveAll<IIamAccountService>();
            services.AddSingleton<IIamAccountService>(IamAccount);
            if (tenantIdentityGenerator is not null)
            {
                services.RemoveAll<ITenantIdentityGenerator>();
                services.AddSingleton(tenantIdentityGenerator);
            }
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

    private static string CreateAccessToken(
        bool superAdmin,
        Guid? accountId,
        Guid? tenantId,
        string? role,
        IReadOnlyCollection<string>? permissions)
    {
        var claims = new List<Claim>
        {
            new("sub", (accountId ?? Guid.NewGuid()).ToString()),
            new("role", superAdmin ? "SUPER_ADMIN" : role ?? "APPLICANT")
        };
        if (tenantId.HasValue)
        {
            claims.Add(new Claim("tenant_id", tenantId.Value.ToString()));
        }
        claims.AddRange((permissions ?? []).Select(permission => new Claim("permission", permission)));
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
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
