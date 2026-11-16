using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BizConnect.Testing.Integration;

/// <summary>Loads the actual API composition/pipeline. Background workers are stopped; auth is never replaced.</summary>
public sealed class ServiceHost(string connection, string apiDirectory, Action<IServiceCollection>? configure = null,
    Type? seedStartup = null, Type? databaseStartup = null) : WebApplicationFactory<Program>
{
    public ConcurrentQueue<Exception> Errors { get; } = new();
    private Type[] contexts = [];
    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        try
        {
            using var scope = host.Services.CreateScope();
            var expected = new NpgsqlConnectionStringBuilder(connection);
            foreach (var type in contexts)
            {
                var db = (DbContext)scope.ServiceProvider.GetRequiredService(type);
                var actual = new NpgsqlConnectionStringBuilder(db.Database.GetConnectionString());
                if (actual.Host != expected.Host || actual.Port != expected.Port || actual.Database != expected.Database)
                    throw new InvalidOperationException("API test escaped its generated database; HTTP requests are blocked.");
            }
            return host;
        }
        catch { host.Dispose(); throw; }
    }
    private sealed class ErrorProvider(ConcurrentQueue<Exception> errors) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new ErrorLogger(errors);
        public void Dispose() { }
        private sealed class ErrorLogger(ConcurrentQueue<Exception> errors) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel level) => level >= LogLevel.Error;
            public void Log<TState>(LogLevel level, EventId id, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            { if (level >= LogLevel.Error && exception is not null) errors.Enqueue(exception); }
        }
    }
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development").UseContentRoot(apiDirectory);
        builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
        builder.ConfigureLogging(logging => logging.AddProvider(new ErrorProvider(Errors)));
        builder.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connection,
            ["Database:AutoMigrate"] = databaseStartup is null ? "false" : "true",
            ["ConnectionStrings:DatabaseAdmin"] = Environment.GetEnvironmentVariable("BIZCONNECT_IT_ADMIN"),
            ["Redis:Enabled"] = "false",
            ["HttpsRedirection:Enabled"] = "false",
            ["DevelopmentManualSeed:Enabled"] = "false",
            ["BootstrapSuperAdmin:Enabled"] = "false",
            ["NotificationBroker:Enabled"] = "false",
        }));
        builder.ConfigureServices(s =>
        {
            if (seedStartup is not null)
                Assert.Contains(s, x => x.ServiceType == typeof(IHostedService) && x.ImplementationType == seedStartup);
            if (databaseStartup is not null)
                Assert.Contains(s, x => x.ServiceType == typeof(IHostedService) && x.ImplementationType == databaseStartup);
            foreach (var hosted in s.Where(x => x.ServiceType == typeof(IHostedService) &&
                (seedStartup is null || x.ImplementationType != seedStartup) &&
                (databaseStartup is null || x.ImplementationType != databaseStartup)).ToArray()) s.Remove(hosted);
            configure?.Invoke(s);
            contexts = s.Select(x => x.ServiceType).Where(x => x != typeof(DbContext) && typeof(DbContext).IsAssignableFrom(x)).Distinct().ToArray();
        });
    }
    public static string DirectoryFor(string service, string api)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))) dir = dir.Parent;
        return Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Repository root missing"), "services", service, "src", api);
    }
    public async Task AssertAnonymousDenied(params string[] paths)
    {
        using var client = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        foreach (var path in paths)
        {
            using var response = await client.GetAsync(path);
            Assert.True(response.StatusCode == HttpStatusCode.Unauthorized, $"{path}: expected 401, got {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        }
    }
}
