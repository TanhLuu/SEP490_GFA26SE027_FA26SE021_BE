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
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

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
    private readonly bool verifiedMatching;
    private readonly bool verifiedMeetingAccounts;
    private readonly IClock? clock;
    private readonly bool memberReferralEnabled;
    private readonly bool eventVerificationEnabled;
    private readonly bool verifiedStorage;
    private readonly string? postgresConnectionString;
    private readonly IInterceptor[] postgresInterceptors;
    public FoundationFactory(IClock? clock = null, bool associationTestBoundary = false,
        bool memberReferralEnabled = false, bool eventVerificationEnabled = false, bool verifiedStorage = false, bool verifiedMeetingAccounts = false,
        bool verifiedMatching = false, string? postgresConnectionString = null, IInterceptor[]? postgresInterceptors = null)
    {
        this.clock = clock;
        this.memberReferralEnabled = memberReferralEnabled; this.eventVerificationEnabled = eventVerificationEnabled;
        this.verifiedStorage = verifiedStorage;
        this.verifiedMeetingAccounts = verifiedMeetingAccounts;
        this.verifiedMatching = verifiedMatching;
        this.postgresConnectionString = postgresConnectionString;
        this.postgresInterceptors = postgresInterceptors ?? [];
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
            ["Logging:LogLevel:Default"] = "Warning"
        }) builder.UseSetting(pair.Key, pair.Value);
        if (verifiedMatching) builder.UseSetting("Matching:TimeoutSeconds", "1");
        builder.ConfigureServices(services =>
        {
            services.AddHttpClient<BizConnect.B2BNetworking.API.Security.IamUserAuthority>()
                .ConfigurePrimaryHttpMessageHandler(() => Iam);
            services.RemoveAll<IB2BPackageAccess>();
            services.AddSingleton<IB2BPackageAccess>(Packages);
            services.RemoveAll<ICompanyAuthority>();
            services.AddScoped<ICompanyAuthority, TestCompanyAuthority>();
            services.AddSingleton(Authority);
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
            services.RemoveAll<Application.Messaging.IRealtimeMessagePublisher>();
            services.AddScoped<Application.Messaging.IRealtimeMessagePublisher, TestRealtimePublisher>();
            if (verifiedStorage)
            {
                services.RemoveAll<Application.Messaging.IPrivateMessageAttachmentStore>();
                services.AddScoped<Application.Messaging.IPrivateMessageAttachmentStore, TestPrivateAttachmentStore>();
            }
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
        string key = Key, bool expired = false, string role = "BUSINESS_OWNER", bool includeAccount = true,
        Guid? tenantId = null, bool staffPermission = false, Guid? accountId = null)
    {
        return IamContractFixture.Token(companyId, accountId ?? Guid.NewGuid(), role, tenantId, staffPermission,
            issuer, audience, key != Key, expired, includeAccount);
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

// Synthetic Phase-4 contracts only; none is a production role/catalog/entitlement.
public sealed class TestAssociationIntroductionAccess(ICurrentActor actor) : Application.Networking.IAssociationIntroductionAccess
{
    public Guid RequireManager(Guid tenant)
    {
        if (actor.AccountId is null) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (tenant == Guid.Empty || actor.ScopeType != "TENANT" || actor.TenantId != tenant ||
            !(actor.Role == "ASSOCIATION_ADMIN" || actor.Role == "CUSTOM" && actor.Permissions.Contains("B2B_OPPORTUNITY_MANAGE")))
            throw new RequestFailure(403, "ASSOCIATION_TENANT_ACTOR_REQUIRED");
        return actor.AccountId.Value;
    }
}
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
        foreach (var entity in modelBuilder.Model.GetEntityTypes().Where(x =>
            x.ClrType == typeof(Domain.BusinessNeed) || x.ClrType == typeof(Domain.BusinessNeedScope) ||
            x.ClrType == typeof(Domain.TradeOpportunity) || x.ClrType == typeof(Domain.OpportunityInvitation) ||
            x.ClrType == typeof(Domain.SavedOpportunity) || x.ClrType == typeof(Domain.BusinessIntroduction) ||
            x.ClrType == typeof(Domain.Connection) || x.ClrType == typeof(Domain.ConnectionContext) ||
            x.ClrType == typeof(Domain.ConnectionHistory) || x.ClrType == typeof(Domain.Conversation) ||
            x.ClrType == typeof(Domain.Message) || x.ClrType == typeof(Domain.MessageReceipt) ||
            x.ClrType == typeof(Domain.Meeting) || x.ClrType == typeof(Domain.MeetingParticipant) ||
            x.ClrType == typeof(Domain.MeetingHistory) || x.ClrType == typeof(Domain.ConnectionOutcome) ||
            x.ClrType == typeof(Domain.OutcomeConfirmation) || x.ClrType == typeof(Domain.BusinessCard)))
            foreach (var property in entity.GetProperties().Where(x =>
                (Nullable.GetUnderlyingType(x.ClrType) ?? x.ClrType) == typeof(DateTimeOffset)))
                property.SetValueConverter(new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTimeOffset, long>(
                    value => value.UtcTicks, value => new DateTimeOffset(value, TimeSpan.Zero)));
    }
}

// Synthetic test authorization only. No production IAM permission or staff role is invented.
public sealed class TestAssociationOpportunityAccess(ICurrentActor actor) : Application.Opportunities.IAssociationOpportunityAccess
{
    public Guid RequireManager(Guid tenantId)
    {
        if (actor.AccountId is null || actor.AccountId == Guid.Empty) throw new RequestFailure(401, "TRUSTED_ACTOR_REQUIRED");
        if (actor.ScopeType != "TENANT" || actor.TenantId != tenantId ||
            !(actor.Role == "ASSOCIATION_ADMIN" ||
              actor.Role == "CUSTOM" && actor.Permissions.Contains("B2B_OPPORTUNITY_MANAGE")))
            throw new RequestFailure(403, "ASSOCIATION_TENANT_ACTOR_REQUIRED");
        return actor.AccountId.Value;
    }
}
