using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.Notification.API.Security;
using BizConnect.Notification.Application.Administration;
using BizConnect.Notification.Infrastructure.Administration;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using BizConnect.Notification.Application.EmailDelivery;

namespace BizConnect.Notification.IntegrationTests;

internal static class AdministrationTestSupport
{
    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    public static Guid Actor { get; } = Guid.NewGuid();
    public sealed class Keys : ICredentialKeySource
    {
        private readonly byte[] key = RandomNumberGenerator.GetBytes(32);
        public string CurrentVersion => "test";
        public byte[] GetKey(string version) => key.ToArray();
    }
    public static async Task Seed(PostgresFixture fixture)
    {
        await using var db = fixture.Context();
        await new NotificationSeedService(db, new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
        { ["ReferenceSeed:Enabled"]="true" }).Build(), TimeProvider.System).SeedReferenceAsync();
    }
    public static async Task<T> Run<T>(PostgresFixture fixture, ICredentialCipher cipher, Func<NotificationAdministration,Task<T>> work)
    {
        await using var db = fixture.Context();
        return await work(new NotificationAdministration(db, cipher, TimeProvider.System, new ControlledTransport()));
    }
    public static WebApplicationFactory<Program> Host(PostgresFixture fixture, bool verifiedIdentity = true, bool configuredKey = true, IEmailTransport? transport = null)
    {
        var testKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development"); builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string,string?>
            { ["ConnectionStrings:DefaultConnection"]=fixture.ConnectionString, ["ReferenceSeed:Enabled"]="true",
              ["IamIdentity:BaseUrl"]="http://iam.example.test/",
              ["CredentialEncryption:CurrentKeyVersion"]=configuredKey ? "test" : null, ["CredentialEncryption:Keys:test"]=configuredKey ? testKey : null }));
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<NotificationDbContext>>(); services.RemoveAll<NotificationDbContext>();
                services.AddDbContext<NotificationDbContext>(options => options.UseNpgsql(fixture.ConnectionString,
                    postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory",fixture.Schema)));
                if (verifiedIdentity) { services.RemoveAll<ITrustedNotificationIdentity>(); services.AddSingleton<ITrustedNotificationIdentity, VerifiedTestIdentity>(); }
                else services.AddHttpClient<ITrustedNotificationIdentity, IamNotificationIdentity>()
                    .ConfigurePrimaryHttpMessageHandler(() => new RejectingIam());
                services.RemoveAll<IEmailTransport>(); services.AddSingleton<IEmailTransport>(transport ?? new ControlledTransport());
            });
        });
    }
    // Exercise the real IAM boundary without depending on an application IAM process.
    private sealed class RejectingIam : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.Unauthorized));
    }
    public sealed class ControlledTransport : IEmailTransport
    {
        public TransportCategory Category { get; set; } = TransportCategory.Success;
        public int Verifications { get; private set; }
        public int Sends { get; private set; }
        public EmailConnection? LastConfiguration { get; private set; }
        public Task<EmailTransportResult> VerifyAsync(EmailConnection configuration, CancellationToken ct)
        { Verifications++; LastConfiguration=configuration; return Task.FromResult(new EmailTransportResult(Category)); }
        public Task<EmailTransportResult> SendAsync(EmailConnection configuration, TransientEmail message, CancellationToken ct)
        { Sends++; return Task.FromResult(new EmailTransportResult(Category)); }
    }
    // This controlled identity substitute exists exclusively in the test assembly. Runtime never trusts this header.
    private sealed class VerifiedTestIdentity : ITrustedNotificationIdentity
    {
        public Task<ClaimsPrincipal?> Verify(HttpRequest request, CancellationToken ct)
        {
            if (!request.Headers.TryGetValue("X-Test-Actor",out var role)) return Task.FromResult<ClaimsPrincipal?>(null);
            // Test-only verified identities let HTTP rate-limit tests distinguish accounts. Production never reads this header.
            var account = Guid.TryParse(request.Headers["X-Test-Account"], out var supplied) && supplied != Guid.Empty ? supplied : Actor;
            var claims = new[] { new Claim(ClaimTypes.NameIdentifier, role == "NO_ACCOUNT" ? "invalid" : account.ToString()),
                new Claim("role",role == "WRONG_SCOPE" || role == "CUSTOM_SA" || role == "NO_ACCOUNT" ? "SUPER_ADMIN" : role.ToString()),
                new Claim("roleType",role == "CUSTOM_SA" ? "CUSTOM" : "SYSTEM"),
                new Claim("scopeType",role == "SUPER_ADMIN" || role == "CUSTOM_SA" || role == "NO_ACCOUNT" ? "PLATFORM" : "TENANT") };
            return Task.FromResult<ClaimsPrincipal?>(new(new ClaimsIdentity(claims,"ControlledTestBoundary")));
        }
    }
    private sealed class EnvironmentStub : IHostEnvironment
    {
        public string EnvironmentName { get;set; } = "Development";
        public string ApplicationName { get;set; } = "Test";
        public string ContentRootPath { get;set; } = "";
        public IFileProvider ContentRootFileProvider { get;set; } = new NullFileProvider();
    }
}
