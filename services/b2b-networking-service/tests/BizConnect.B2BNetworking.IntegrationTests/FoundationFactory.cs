using System.Data.Common;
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
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;

namespace BizConnect.B2BNetworking.IntegrationTests;

// RS256 session JWTs plus a controlled HTTP implementation of the current live IAM contract.
public sealed class FoundationFactory : WebApplicationFactory<Program>
{
    internal ControlledPackageAccess Packages { get; } = new();
    // Variant marker only; RSA keys are generated in IamContractFixture.
    public const string Key = "trusted-rsa-variant";
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    public IamContractFixture Iam { get; } = new();
    public SqlCapture Sql { get; } = new();
    public CompanyAuthorityTestState Authority { get; } = new();
    public MessagingTestState Messaging { get; } = new();
    public MeetingTestState Meetings { get; } = new();
    public MatchingTestState Matching { get; } = new();
    public TestRecommendationNotifier RecommendationPushes { get; } = new();
    private readonly bool verifiedMatching;
    private readonly bool verifiedMeetingAccounts;
    private readonly IClock? clock;
    private readonly bool memberReferralEnabled;
    private readonly bool eventVerificationEnabled;
    public string AttachmentStoragePath { get; } = Path.Combine(Path.GetTempPath(), "BizConnect.MessageTests", Guid.NewGuid().ToString("N"));
    private readonly string? postgresConnectionString;
    private readonly IInterceptor[] postgresInterceptors;
    private readonly Application.MembershipBenefits.IMemberBenefitBoundary? memberBenefits;
    public FoundationFactory(IClock? clock = null,
        bool memberReferralEnabled = false, bool eventVerificationEnabled = false, bool verifiedMeetingAccounts = false,
        bool verifiedMatching = false, string? postgresConnectionString = null, IInterceptor[]? postgresInterceptors = null,
        Application.MembershipBenefits.IMemberBenefitBoundary? memberBenefits = null)
    {
        this.clock = clock;
        this.memberReferralEnabled = memberReferralEnabled; this.eventVerificationEnabled = eventVerificationEnabled;
        this.verifiedMeetingAccounts = verifiedMeetingAccounts;
        this.verifiedMatching = verifiedMatching;
        this.postgresConnectionString = postgresConnectionString;
        this.postgresInterceptors = postgresInterceptors ?? [];
        this.memberBenefits = memberBenefits;
        if (postgresConnectionString is null) connection.Open();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureLogging(logging => logging.ClearProviders());
        foreach (var pair in new Dictionary<string, string>
        {
            ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=b2b_networking_db",
            ["B2BUserAuthentication:Issuer"] = "test-issuer",
            ["B2BUserAuthentication:Audience"] = "test-b2b",
            ["B2BUserAuthentication:KeyId"] = "test-iam-key",
            ["B2BUserAuthentication:PublicKeyPem"] = IamContractFixture.PublicKey,
            ["B2BUserAuthentication:IamBaseUrl"] = "https://localhost:5100/",
            ["B2BUserAuthentication:AllowedAuthority"] = "localhost:5100",
            ["Logging:LogLevel:Default"] = "Warning",
            // Tests drive recommendation refresh explicitly (RecommendationMaintenance/RecommendationRefresher).
            ["PartnerRecommendations:Enabled"] = "false",
            // Request/concurrency tests own their writes; background quota reconciliation
            // is tested separately and must not race against fixture setup or HTTP requests.
            ["MembershipBenefits:BaselineWorkerEnabled"] = "false",
            ["MembershipBenefits:ReleaseWorkerEnabled"] = "false",
            // Outbox delivery is exercised explicitly; do not let Development
            // user secrets start a real notifier during mutation/concurrency tests.
            ["NotificationInApp:BaseUrl"] = "",
            ["Messaging:AttachmentStoragePath"] = AttachmentStoragePath
        }) builder.UseSetting(pair.Key, pair.Value);
        if (verifiedMatching) builder.UseSetting("Matching:TimeoutSeconds", "1");
        builder.ConfigureServices(services =>
        {
            // Lifecycle tests invoke maintenance explicitly with their fake clock.
            // Its scheduled initial sweep would otherwise add a third DB transaction
            // to tests synchronizing exactly two concurrent HTTP mutations.
            foreach (var worker in services.Where(x => x.ServiceType == typeof(IHostedService)
                && x.ImplementationType == typeof(Infrastructure.Integration.B2BLifecycleWorker)).ToArray())
                services.Remove(worker);
            services.AddHttpClient<BizConnect.B2BNetworking.API.Security.IamUserAuthority>()
                .ConfigurePrimaryHttpMessageHandler(() => Iam);
            services.RemoveAll<IB2BPackageAccess>();
            services.AddSingleton<IB2BPackageAccess>(Packages);
            services.RemoveAll<ICompanyAuthority>();
            services.AddScoped<ICompanyAuthority, TestCompanyAuthority>();
            services.AddSingleton(Authority);
            if (memberBenefits is not null)
            {
                services.RemoveAll<Application.MembershipBenefits.IMemberBenefitBoundary>();
                services.AddSingleton(memberBenefits);
            }
            services.RemoveAll<DbContextOptions<B2BNetworkingDbContext>>();
            services.RemoveAll<B2BNetworkingDbContext>();
            if (postgresConnectionString is null)
                services.AddDbContext<B2BNetworkingDbContext>(options => options.UseSqlite(connection).AddInterceptors(Sql)
                    .ReplaceService<IModelCustomizer, SqliteNeedModelCustomizer>());
            else
                services.AddDbContext<B2BNetworkingDbContext>(options => options.UseNpgsql(postgresConnectionString).AddInterceptors(postgresInterceptors));
            if (clock is not null) { services.RemoveAll<IClock>(); services.AddSingleton(clock); }
            if (memberReferralEnabled)
            {
                services.RemoveAll<Application.Networking.IMemberReferralFeatureGate>();
                services.AddScoped<Application.Networking.IMemberReferralFeatureGate, TestMemberReferralFeatureGate>();
            }
            if (eventVerificationEnabled)
            {
                services.RemoveAll<Application.Networking.IEventConnectionVerifier>();
                services.AddScoped<Application.Networking.IEventConnectionVerifier, TestEventConnectionVerifier>();
            }
            services.AddSingleton(Messaging);
            services.RemoveAll<Application.Recommendations.IRecommendationNotifier>();
            services.AddSingleton<Application.Recommendations.IRecommendationNotifier>(RecommendationPushes);
            if (verifiedMatching)
            {
                services.AddSingleton(Matching);
                services.RemoveAll<Application.Matching.IB2BMatchingAiClient>();
                services.AddScoped<Application.Matching.IB2BMatchingAiClient, TestMatchingAiClient>();
            }
            if (verifiedMeetingAccounts)
            {
                services.AddSingleton(Meetings);
                services.RemoveAll<Application.Meetings.IMeetingParticipantVerifier>();
                services.AddScoped<Application.Meetings.IMeetingParticipantVerifier, TestMeetingParticipantVerifier>();
            }
            services.RemoveAll<Application.BusinessCards.IBusinessCardProfiles>();
            services.AddScoped<Application.BusinessCards.IBusinessCardProfiles, TestCardProfiles>();
            services.RemoveAll<Application.BusinessCards.IBusinessCardOwnerProfile>();
            services.AddScoped<Application.BusinessCards.IBusinessCardOwnerProfile, TestCardOwnerProfile>();
            services.RemoveAll<Application.Messaging.IRealtimeMessagePublisher>();
            services.AddScoped<Application.Messaging.IRealtimeMessagePublisher, TestRealtimePublisher>();

        });
    }

    public async Task InitializeAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<B2BNetworkingDbContext>();
        await db.Database.EnsureCreatedAsync();
        if (!await db.BusinessPostPolicies.AnyAsync()) { db.BusinessPostPolicies.Add(BizConnect.B2BNetworking.Domain.BusinessPostPolicy.Initialize(30)); await db.SaveChangesAsync(); }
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
        string key = Key, bool expired = false, string role = "BUSINESS_OWNER", bool includeAccount = true,
        Guid? tenantId = null, bool staffPermission = false, Guid? accountId = null)
    {
        return IamContractFixture.Token(companyId, accountId ?? Guid.NewGuid(), role, tenantId, staffPermission,
            issuer, audience, key != Key, expired, includeAccount);
    }

    public static IntegrationEnvelope Event(Guid? eventId = null) =>
        new(eventId ?? Guid.NewGuid(), "test.projection", "test.company-membership", null, null, 1, "{}", DateTimeOffset.UtcNow);

    public static UpsertCompanySearchProjectionCommand Company(Guid companyId, string name = "Company",
        long version = 1, string status = "ACTIVE", Guid? eventId = null) =>
        new(Event(eventId), companyId, name, "Directory description", null, status, version, DateTimeOffset.UtcNow);

    public static UpsertCompanyMembershipProjectionCommand Membership(Guid tenant, Guid company, Guid? membershipId = null,
        long version = 1, string status = "ACTIVE") =>
        new(Event(), membershipId ?? Guid.NewGuid(), tenant, company, null, status, version, DateTimeOffset.UtcNow);

    private void CleanPrivateFiles()
    {
        var expected = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "BizConnect.MessageTests")) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(AttachmentStoragePath);
        if (!path.StartsWith(expected, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Unexpected test storage path");
        if (!Directory.Exists(path)) return;
        foreach (var file in Directory.EnumerateFiles(path, "*.bin", SearchOption.TopDirectoryOnly)) File.Delete(file);
        Directory.Delete(path, recursive: false);
    }
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) { connection.Dispose(); CleanPrivateFiles(); }
    }
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await connection.DisposeAsync();
        CleanPrivateFiles();
    }
}

public sealed class TestRecommendationNotifier : Application.Recommendations.IRecommendationNotifier
{
    public List<(Guid Owner, Guid Need, Guid Tenant, int NewCount)> Pushes { get; } = [];
    public Task NewRecommendationsAsync(Guid ownerCompanyId, Guid businessNeedId, Guid tenantId, int newCount, CancellationToken ct)
    {
        lock (Pushes) Pushes.Add((ownerCompanyId, businessNeedId, tenantId, newCount));
        return Task.CompletedTask;
    }
}

// Synthetic Phase-4 contracts only; none is a production role/catalog/entitlement.
public sealed class TestMemberReferralFeatureGate(B2BNetworkingDbContext db) : Application.Networking.IMemberReferralFeatureGate
{
    public Task RequireEnabledAsync(Guid tenant, Guid company, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) throw new InvalidOperationException("Feature gate called inside transaction");
        return Task.CompletedTask;
    }
}
public sealed class TestEventConnectionVerifier(B2BNetworkingDbContext db) : Application.Networking.IEventConnectionVerifier
{
    public Task<Application.Networking.EventContextProof> VerifyAsync(Guid eventId, Guid tenant, Guid requester, Guid target, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null) throw new InvalidOperationException("Event verification called inside transaction");
        return Task.FromResult(new Application.Networking.EventContextProof(eventId, tenant, Domain.CompanyPair.Create(requester, target), true));
    }
}


public sealed class SqlCapture : DbCommandInterceptor
{
    public List<string> Commands { get; } = [];
    public bool FailOutboxWrites { get; set; }
    public bool FailAttachmentWrites { get; set; }
    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Commands.Add(command.CommandText);
        if (FailAttachmentWrites && command.CommandText.Contains("INSERT INTO \"MessageAttachment\"", StringComparison.Ordinal))
            throw new InvalidOperationException("Test-injected attachment metadata persistence failure");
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
        // PostgreSQL owns the monotonic identity. SQLite is only a legacy HTTP test double;
        // history-clear ordering/concurrency is verified against disposable PostgreSQL.
        modelBuilder.Entity<Domain.Message>().Property(m => m.Sequence).ValueGeneratedNever();
        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(x =>
            x.ClrType == typeof(Domain.MeasurementUnit) || x.ClrType == typeof(Domain.BusinessNeed) || x.ClrType == typeof(Domain.BusinessNeedScope) ||
            x.ClrType == typeof(Domain.SavedPost) || x.ClrType == typeof(Domain.BusinessIntroduction) ||
            x.ClrType == typeof(Domain.Connection) || x.ClrType == typeof(Domain.ConnectionContext) ||
            x.ClrType == typeof(Domain.ConnectionHistory) || x.ClrType == typeof(Domain.Conversation) ||
            x.ClrType == typeof(Domain.Message) || x.ClrType == typeof(Domain.MessageReceipt) || x.ClrType == typeof(Domain.ConversationHistoryClear) ||
            x.ClrType == typeof(Domain.Meeting) || x.ClrType == typeof(Domain.MeetingParticipant) ||
            x.ClrType == typeof(Domain.MeetingHistory) ||
            x.ClrType == typeof(Domain.NeedRecommendationSet) ||
            x.ClrType == typeof(Domain.NeedRecommendationFeedback) || x.ClrType == typeof(Infrastructure.Persistence.AiCandidateSync)))
            foreach (var property in entity.GetProperties().Where(x =>
                (Nullable.GetUnderlyingType(x.ClrType) ?? x.ClrType) == typeof(DateTimeOffset)))
                property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
                    value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero)));
    }
}

// Synthetic test authorization only. No production IAM permission or staff role is invented.
