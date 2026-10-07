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

public sealed class AccountApiFactory(PostgresFixture fixture, int permitLimit = 10000, int loginLimit = 10000, int refreshLimit = 10000, int mfaLimit = 10000, bool authorizationSeed = false, bool developmentAdminSeed = false, bool developmentDataSeed = false, IReadOnlyDictionary<string, string>? settings = null) : WebApplicationFactory<Program>
{
    public CapturingSender Sender { get; } = new();
    public CapturingInvitationSender Invitations { get; } = new();
    public TestClock Clock { get; } = new();
    public CapturingLogs Logs { get; } = new();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        if (settings is not null) foreach (var setting in settings) builder.UseSetting(setting.Key, setting.Value);
        // Tests use Development for existing API fixtures, but never implicitly seed the shared demo identity.
        builder.UseSetting("DevelopmentSuperAdmin:Enabled", developmentAdminSeed.ToString());
        builder.UseSetting("DevelopmentSeed:Enabled", developmentDataSeed.ToString());
        builder.WithTestAuthentication();
        builder.UseSetting("AuthorizationSeed:Enabled", authorizationSeed.ToString());
        builder.UseSetting("InvitationRateLimit:PermitLimit", "10000");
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
            services.RemoveAll<IAccountActionMessageSender>();
            services.AddSingleton<IAccountActionMessageSender>(Sender);
            services.RemoveAll<IAccessInvitationMessageSender>();
            services.AddSingleton<IAccessInvitationMessageSender>(Invitations);
        });
    }
}
