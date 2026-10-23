using System.Collections.Concurrent;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Domain.Enums;
using BizConnect.IAM.Infrastructure.Persistence;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using BizConnect.IAM.IntegrationTests.Authentication;

namespace BizConnect.IAM.IntegrationTests.Accounts;

public sealed class TestClock : TimeProvider
{
    private long _ticks = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero).Ticks;
    public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);
    public void Advance(TimeSpan time) => Interlocked.Add(ref _ticks, time.Ticks);
}

public sealed class CapturedMessage
{
    public required string Email { get; init; }
    public required string Token { get; init; }
    public AccountActionTokenPurpose Purpose { get; init; }
}

public sealed class CapturingSender : IAccountActionMessageSender
{
    public ConcurrentQueue<CapturedMessage> Messages { get; } = new();
    public bool Fail { get; set; }
    public Task SendAsync(Guid accountId, string email, string displayName, AccountActionTokenPurpose purpose, string rawToken, DateTimeOffset expiresAt, CancellationToken ct)
    {
        if (Fail) throw new InvalidOperationException("Test provider exception with secret " + rawToken);
        Messages.Enqueue(new() { Email = email, Token = rawToken, Purpose = purpose });
        return Task.CompletedTask;
    }
    public string LastToken(string email, AccountActionTokenPurpose purpose)
        => Messages.Last(x => x.Email == email && x.Purpose == purpose).Token;
}

public sealed class CapturingLogs : ILoggerProvider
{
    public ConcurrentQueue<string> Entries { get; } = new();
    public ILogger CreateLogger(string categoryName) => new CaptureLogger(Entries);
    public void Dispose() { }
    private sealed class CaptureLogger(ConcurrentQueue<string> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel level) => true;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => entries.Enqueue(formatter(state, exception) + exception?.ToString());
    }
}

public sealed class AccountApiFactory(PostgresFixture fixture, int permitLimit = 10000, int loginLimit = 10000, int refreshLimit = 10000, int mfaLimit = 10000, bool authorizationSeed = false, bool developmentDataSeed = false, IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    public CapturingSender Sender { get; } = new();
    public TestClock Clock { get; } = new();
    public CapturingLogs Logs { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("PersonalData:AllowEphemeralTestKeys", "true");
        if (settings is not null) foreach (var setting in settings) builder.UseSetting(setting.Key, setting.Value);
        // Tests explicitly opt into ordinary Development fixtures; no implicit administrator seeder exists.
        builder.UseSetting("DevelopmentSeed:Enabled", developmentDataSeed.ToString());
        builder.WithTestAuthentication();
        builder.UseSetting("AuthorizationSeed:Enabled", authorizationSeed.ToString());
        builder.UseSetting("MfaRateLimit:PermitLimit", mfaLimit.ToString());
        builder.UseSetting("AuthenticationRateLimit:LoginPermitLimit", loginLimit.ToString());
        builder.UseSetting("AuthenticationRateLimit:RefreshPermitLimit", refreshLimit.ToString());
        builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
        builder.UseSetting("AuthRateLimit:PermitLimit", permitLimit.ToString());
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IAMDbContext>();
            services.RemoveAll<DbContextOptions<IAMDbContext>>();
            services.AddScoped(_ => fixture.CreateContext());
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<ITenantMutationGate>();
            services.AddSingleton<ITenantMutationGate, ActiveTenantFixture>();
            services.RemoveAll<IAccountActionMessageSender>();
            services.AddSingleton<IAccountActionMessageSender>(Sender);
        });
    }
}

internal sealed class ActiveTenantFixture : ITenantMutationGate
{ public Task<string?> DenialAsync(Guid id, CancellationToken ct) => Task.FromResult<string?>(null); }
