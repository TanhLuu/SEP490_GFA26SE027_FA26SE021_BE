using System.Collections.Concurrent;
using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Content;
using BizConnect.CommunityEvent.Application.Voting;
using BizConnect.CommunityEvent.Application.Events;
using BizConnect.CommunityEvent.Application.External;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace BizConnect.CommunityEvent.IntegrationTests;

internal sealed class ContentTestHost : WebApplicationFactory<Program>
{
    public IamFixture Iam { get; } = new();
    public Action<IWebHostBuilder>? IntegrationConfigure { get; set; }
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly bool _useMembershipFake;
    private readonly bool _useVotingFake;
    private readonly bool _useEventFake;
    private readonly TimeProvider? _clock;
    private readonly IAiEventPlanningClient? _planning;
    private readonly string? _postgresConnection;
    private readonly IInterceptor[] _postgresInterceptors;
    public TestEventBoundary EventBoundary { get; } = new();
    public ControlledEventQuota Quota { get; } = new();
    public ControlledCommunityPackages Packages { get; } = new();
    private readonly string? _votingFile;
    public TestVotingBoundary Voting { get; } = new();
    public TestMembershipBoundary Membership { get; } = new();
    public ContentSqlRecorder Sql { get; } = new();
    public Guid Tenant { get; } = Guid.NewGuid();
    public Guid Account { get; } = Guid.NewGuid();
    public Guid Company { get; } = Guid.NewGuid();
    public ContentTestHost(bool useMembershipFake = true, bool useVotingFake = false, bool useEventFake = false, TimeProvider? clock = null,
        IAiEventPlanningClient? planning = null, string? postgresConnection = null, params IInterceptor[] postgresInterceptors)
    {
        _useMembershipFake = useMembershipFake;
        _clock = clock;
        _planning = planning;
        _postgresConnection = postgresConnection;
        _postgresInterceptors = postgresInterceptors;
        _useVotingFake = useVotingFake;
        _useEventFake = useEventFake;
        if (postgresConnection is null && (useVotingFake || useEventFake)) _votingFile = Path.Combine(Path.GetTempPath(), $"community-flow-{Guid.NewGuid():N}.db");
        _connection.Open();
    }

    public CommunityEventDbContext NewDb()
    {
        var options = new DbContextOptionsBuilder<CommunityEventDbContext>();
        if (_postgresConnection is not null)
            return new(options.UseNpgsql(_postgresConnection).AddInterceptors(Sql).AddInterceptors(_postgresInterceptors).Options);
        if (_votingFile is null) options.UseSqlite(_connection);
        else options.UseSqlite($"Data Source={_votingFile};Default Timeout=30;Pooling=False");
        return new(options.ReplaceService<IModelCustomizer, SqliteContentModelCustomizer>().AddInterceptors(Sql).Options);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=unused;Username=test;Password=test");
        Iam.Configure(builder);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services =>
        {
            services.AddDataProtection().UseEphemeralDataProtectionProvider();
            services.RemoveAll<CommunityEventDbContext>();
            services.AddScoped(_ => NewDb());
            services.RemoveAll<IEventQuotaPolicy>();
            services.AddSingleton<IEventQuotaPolicy>(Quota);
            services.RemoveAll<BizConnect.CommunityEvent.Application.Security.ICommunityPackagePolicy>();
            services.AddSingleton<BizConnect.CommunityEvent.Application.Security.ICommunityPackagePolicy>(Packages);
            if (_planning is not null)
            {
                services.RemoveAll<IAiEventPlanningClient>();
                services.AddSingleton(_planning);
            }
            if (_clock is not null) { services.RemoveAll<TimeProvider>(); services.AddSingleton(_clock); }
            if (_useEventFake)
            {
                services.RemoveAll<IEventParticipantBoundary>();
                services.RemoveAll<IEventFeeConfigurationBoundary>();
                services.AddSingleton<IEventParticipantBoundary>(EventBoundary);
                services.AddSingleton<IEventFeeConfigurationBoundary>(EventBoundary);
            }
            if (_useVotingFake)
            {
                services.RemoveAll<IVotingFeatureGate>();
                services.RemoveAll<IVotingEligibilityProvider>();
                services.RemoveAll<IVotingMembershipResolver>();
                services.AddSingleton<IVotingFeatureGate>(Voting);
                services.AddSingleton<IVotingEligibilityProvider>(Voting);
                services.AddSingleton<IVotingMembershipResolver>(Voting);
            }
            if (_useMembershipFake)
            {
                services.RemoveAll<IContentMembershipBoundary>();
                services.AddSingleton<IContentMembershipBoundary>(Membership);
            }
        });
        IntegrationConfigure?.Invoke(builder);
    }

    public async Task<HttpClient> InitializeAsync()
    {
        var client = Client();
        await using var db = NewDb();
        if (_postgresConnection is null) await db.Database.EnsureCreatedAsync();
        return client;
    }

    public HttpClient Client(string role = "ASSOCIATION_ADMIN", Guid? tenant = null, Guid? account = null,
        bool permission = false, string? scope = null, Guid? unit = null, bool surveyPermissions = false, bool votingPermissions = false,
        bool eventPermissions = false, Guid? company = null, bool checkInPermissions = false, bool planningPermissions = false)
    {
        var client = CreateClient();
        var claims = new List<Claim>
        {
            new("sub", (account ?? Account).ToString()), new("role", role),
            new("tenant_id", (tenant ?? Tenant).ToString()), new("company_id", (company ?? Company).ToString())
        };
        if (permission)
        {
            claims.Add(new("permission", "COMMUNITY_CONTENT_MANAGE"));
            claims.Add(new("permission", "COMMUNITY_CONTENT_READ"));
        }
        if (scope is not null) claims.Add(new("scope_type", scope));
        if (surveyPermissions)
        {
            claims.Add(new("permission", "COMMUNITY_SURVEY_READ"));
            claims.Add(new("permission", "COMMUNITY_SURVEY_MANAGE"));
            claims.Add(new("permission", "COMMUNITY_SURVEY_RESPOND"));
        }
        if (unit is not null) claims.Add(new("unit_id", unit.ToString()!));
        if (votingPermissions)
        {
            claims.Add(new("permission", "COMMUNITY_VOTING_READ"));
            claims.Add(new("permission", "COMMUNITY_VOTING_MANAGE"));
            claims.Add(new("permission", "COMMUNITY_VOTING_CAST"));
        }
        if (eventPermissions)
        {
            claims.Add(new("permission", "COMMUNITY_EVENT_READ"));
            claims.Add(new("permission", "COMMUNITY_EVENT_MANAGE"));
            claims.Add(new("permission", "COMMUNITY_EVENT_REGISTER"));
        }
        if (checkInPermissions)
        {
            claims.Add(new("permission", "COMMUNITY_EVENT_CHECKIN"));
            claims.Add(new("permission", "COMMUNITY_EVENT_ATTENDANCE_READ"));
        }
        if (planningPermissions) claims.Add(new("permission", "COMMUNITY_EVENT_AI_PLAN"));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Iam.Token(claims));
        return client;
    }

    public string Articles => $"/api/tenants/{Tenant}/articles";
    public string Categories => $"/api/tenants/{Tenant}/content/categories";
    public string Feed => $"/api/tenants/{Tenant}/content/feed";

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _connection.DisposeAsync();
        if (_votingFile is not null) File.Delete(_votingFile);
    }
}

internal sealed class TestMembershipBoundary : IContentMembershipBoundary
{
    public bool Unavailable { get; set; }
    public bool ValidAudience { get; set; } = true;
    public bool Active { get; set; }
    public bool CompanyUsable { get; set; } = true;
    public Guid[] TierIds { get; set; } = [];
    public Guid[] UnitIds { get; set; } = [];
    public bool WrongContext { get; set; }
    public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct)
    {
        if (Unavailable) throw new ExternalDependencyUnavailableException();
        return Task.FromResult(ValidAudience);
    }
    public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct)
    {
        if (Unavailable) throw new ExternalDependencyUnavailableException();
        return Task.FromResult(new ContentReaderContext(WrongContext ? Guid.NewGuid() : tenantId, accountId, companyId,
            CompanyUsable, Active, TierIds, UnitIds));
    }
}

// SQLite cannot order DateTimeOffset. Only the test provider converts UTC values to integers;
// production Npgsql mappings and migration checks continue to use timestamptz.
internal sealed class SqliteContentModelCustomizer(ModelCustomizerDependencies dependencies) : ModelCustomizer(dependencies)
{
    public override void Customize(ModelBuilder modelBuilder, DbContext context)
    {
        base.Customize(modelBuilder, context);
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
            foreach (var property in entity.GetProperties())
                if (property.ClrType == typeof(DateTimeOffset) || property.ClrType == typeof(DateTimeOffset?))
                    property.SetValueConverter(new ValueConverter<DateTimeOffset, long>(
                        value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero)));
    }
}

internal sealed class ContentSqlRecorder : DbCommandInterceptor
{
    public ConcurrentQueue<string> Commands { get; } = new();
    public bool FailAfterOutboxInsert { get; set; }
    public string? FailAfterInsertTable { get; set; }
    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        Commands.Enqueue(command.CommandText);
        return ValueTask.FromResult(result);
    }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Commands.Enqueue(command.CommandText);
        return ValueTask.FromResult(result);
    }
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
        DbDataReader result, CancellationToken cancellationToken = default)
    {
        var sql = command.CommandText.Replace("\"", "");
        if ((FailAfterOutboxInsert && sql.Contains("INSERT INTO outbox_messages ", StringComparison.Ordinal)) ||
            (FailAfterInsertTable is not null && sql.Contains($"INSERT INTO {FailAfterInsertTable} ", StringComparison.Ordinal)))
        {
            result.Dispose();
            throw new InvalidOperationException("Injected test-only failure after outbox insert.");
        }
        return ValueTask.FromResult(result);
    }
}
