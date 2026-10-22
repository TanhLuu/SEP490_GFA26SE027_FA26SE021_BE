using System.Net;
using System.Text.Json;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace BizConnect.Notification.IntegrationTests;

public sealed class StartupWorkflowTests
{
    [Fact, Trait("Suite", "API")]
    public async Task Development_startup_and_restart_preserve_seed_and_report_external_smtp_not_verified()
    {
        await using var fixture = new PostgresFixture(); await fixture.InitializeAsync();
        for (var start = 0; start < 2; start++)
        {
            await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Development");
                builder.UseSetting("ConnectionStrings:DefaultConnection", fixture.ConnectionString);
                builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
                { ["ConnectionStrings:DefaultConnection"] = fixture.ConnectionString, ["ReferenceSeed:Enabled"] = "true" }));
                // Npgsql's default migration-history probe targets public. The real app still uses public;
                // this HTTP workflow must use its owned fixture history schema as well as its SearchPath.
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<DbContextOptions<NotificationDbContext>>();
                    services.RemoveAll<NotificationDbContext>();
                    services.AddDbContext<NotificationDbContext>(options => options.UseNpgsql(fixture.ConnectionString,
                        postgres => postgres.MigrationsHistoryTable("__EFMigrationsHistory", fixture.Schema)));
                });
            });
            using var client = factory.CreateClient();
            foreach (var path in new[] { "/health", "/health/live", "/health/ready" })
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
            var info = JsonDocument.Parse(await client.GetStringAsync("/api/system/info"));
            Assert.Equal("SMTP_TRANSPORT_IMPLEMENTED", info.RootElement.GetProperty("emailDelivery").GetString());
            Assert.Equal("NOT_VERIFIED", info.RootElement.GetProperty("externalSmtpVerification").GetString());
            var swagger = JsonDocument.Parse(await client.GetStringAsync("/swagger/v1/swagger.json"));
            Assert.Equal(ApiSurface.Expected, ApiSurface.Of(swagger));
            Assert.True(swagger.RootElement.GetProperty("paths").TryGetProperty("/api/system/info", out _));
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/swagger/index.html")).StatusCode);
            var missing = await client.GetAsync("/api/email-configurations"); Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
            var problem = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()); Assert.Equal(404, problem.RootElement.GetProperty("status").GetInt32());
            await using var db = fixture.Context();
            Assert.Equal(ReferenceCatalog.Topics, await db.NotificationTopics.CountAsync()); Assert.Equal(ReferenceCatalog.TemplateCount, await db.NotificationTemplates.CountAsync());
            Assert.Equal(ReferenceCatalog.Versions, await db.NotificationTemplateVersions.CountAsync()); Assert.Single(await db.NotificationProviders.ToListAsync());
            Assert.Empty(await db.EmailConfigurations.ToListAsync()); Assert.Empty(await db.DeliveryAttempts.ToListAsync());
            Assert.All(await db.NotificationProviders.ToListAsync(), p => Assert.Equal(CatalogStatus.INACTIVE, p.Status));
            // Activated version content is immutable (edits create a new version); a renamed template is an admin edit the seed must keep.
            var template = await db.NotificationTemplates.OrderBy(t => t.Code).FirstAsync();
            if (start == 0) { template.Name = "Administrator edit survives host restart"; await db.SaveChangesAsync(); }
            else Assert.Contains(await db.NotificationTemplates.ToListAsync(), t => t.Name == "Administrator edit survives host restart");
        }
    }
}
