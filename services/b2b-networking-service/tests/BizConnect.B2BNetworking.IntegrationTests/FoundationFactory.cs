using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BizConnect.B2BNetworking.Application;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using MediatR;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.B2BNetworking.IntegrationTests;

// Explicitly synthetic test mappings, never a claim contract attributed to IAM.
public sealed class FoundationFactory : WebApplicationFactory<Program>
{
    public const string Key = "test-only-signing-key-at-least-32-bytes-long";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    public SqlCapture Sql { get; } = new();
    private readonly IClock? clock;
    public FoundationFactory(IClock? clock = null) { this.clock = clock; connection.Open(); }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        foreach (var pair in new Dictionary<string, string>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=b2b_networking_db",
            ["Jwt:Enabled"] = "true",
            ["Jwt:Issuer"] = "test-issuer",
            ["Jwt:Audience"] = "test-b2b",
            ["Jwt:SigningKey"] = Key,
            ["ActorContract:Verified"] = "true",
            ["ActorContract:AccountIdClaim"] = "test.account",
            ["ActorContract:RoleClaim"] = "test.role",
            ["ActorContract:ScopeTypeClaim"] = "test.scope",
            ["ActorContract:CompanyIdClaim"] = "test.company",
            ["ActorContract:TenantIdClaim"] = "test.tenant",
            ["ActorContract:PermissionClaim"] = "test.permission",
            ["Logging:LogLevel:Default"] = "Warning"
        }) builder.UseSetting(pair.Key, pair.Value);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<B2BNetworkingDbContext>>();
            services.RemoveAll<B2BNetworkingDbContext>();
            services.AddDbContext<B2BNetworkingDbContext>(options => options.UseSqlite(connection).AddInterceptors(Sql)
                .ReplaceService<IModelCustomizer, SqliteNeedModelCustomizer>());
            if (clock is not null) { services.RemoveAll<IClock>(); services.AddSingleton(clock); }
        });
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>().Database.EnsureCreatedAsync();
    }

    public async Task<T> SendAsync<T>(IRequest<T> request)
    {
        using var scope = Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request);
    }

    public async Task InspectAsync(Func<B2BNetworkingDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>());
    }

    public static string Token(Guid companyId, string issuer = "test-issuer", string audience = "test-b2b",
        string key = Key, bool expired = false, string role = "BUSINESS_OWNER", bool includeAccount = true)
    {
        var claims = new List<Claim>
        {
            new("test.company", companyId.ToString()), new("test.role", role), new("test.scope", "COMPANY")
        };
        if (includeAccount) claims.Add(new Claim("test.account", Guid.NewGuid().ToString()));
        var token = new JwtSecurityToken(issuer, audience, claims,
            notBefore: DateTime.UtcNow.AddHours(-2), expires: expired ? DateTime.UtcNow.AddHours(-1) : DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static IntegrationEnvelope Event(Guid? eventId = null) =>
        new(eventId ?? Guid.NewGuid(), "test.projection", "test.company-membership", null, null, 1, "{}", DateTimeOffset.UtcNow);

    public static UpsertCompanySearchProjectionCommand Company(Guid companyId, string name = "Company",
        long version = 1, string visibility = "PUBLIC", string status = "ACTIVE", Guid? eventId = null) =>
        new(Event(eventId), companyId, name, "Directory description", null, visibility, status, version, DateTimeOffset.UtcNow);

    public static UpsertCompanyMembershipProjectionCommand Membership(Guid tenant, Guid company, Guid? membershipId = null,
        long version = 1, string status = "ACTIVE") =>
        new(Event(), membershipId ?? Guid.NewGuid(), tenant, company, null, status, version, DateTimeOffset.UtcNow);

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) connection.Dispose();
    }
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await connection.DisposeAsync();
    }
}

public sealed class SqlCapture : DbCommandInterceptor
{
    public List<string> Commands { get; } = [];
    public bool FailOutboxWrites { get; set; }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Commands.Add(command.CommandText);
        if (FailOutboxWrites && command.CommandText.Contains("INSERT INTO \"OutboxMessage\"", StringComparison.Ordinal))
            throw new InvalidOperationException("Test-injected outbox persistence failure");
        return ValueTask.FromResult(result);
    }
}

// SQLite alone needs an orderable representation of the new time-window fields.
// This replaces a model service only in tests; production stays timestamptz.
public sealed class SqliteNeedModelCustomizer(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(x =>
            x.ClrType == typeof(Domain.BusinessNeed) || x.ClrType == typeof(Domain.BusinessNeedScope)))
            foreach (var property in entity.GetProperties().Where(x =>
                (Nullable.GetUnderlyingType(x.ClrType) ?? x.ClrType) == typeof(DateTimeOffset)))
                property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
                    value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero)));
    }
}
