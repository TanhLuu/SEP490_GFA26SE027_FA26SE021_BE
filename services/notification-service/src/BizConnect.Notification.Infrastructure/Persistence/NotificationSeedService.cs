using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.Notification.Infrastructure.Persistence;

/// <summary>Create-missing-only seed; administrator edits and content history survive restarts.</summary>
public sealed class NotificationSeedService(NotificationDbContext db, IConfiguration configuration, IHostEnvironment environment, TimeProvider clock)
{
    public Task SeedReferenceAsync(CancellationToken ct = default) => configuration.GetValue<bool>("ReferenceSeed:Enabled")
        ? SeedAsync("reference-catalog.json", ct) : Task.CompletedTask;
    public Task SeedDevelopmentAsync(CancellationToken ct = default) => environment.IsDevelopment() && configuration.GetValue<bool>("DevelopmentSeed:Enabled")
        ? SeedAsync("development-catalog.json", ct) : Task.CompletedTask;

    private async Task SeedAsync(string file, CancellationToken ct)
    {
        var assembly = typeof(NotificationSeedService).Assembly;
        await using var input = assembly.GetManifestResourceStream(assembly.GetName().Name + ".Persistence.SeedData." + file)
            ?? throw new InvalidOperationException("Notification seed data resource is missing.");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.Add(new JsonStringEnumConverter());
        var catalog = await JsonSerializer.DeserializeAsync<SeedCatalog>(input, options, ct)
            ?? throw new InvalidOperationException("Notification seed data is invalid.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Both seed kinds share a transaction-scoped DB lock; concurrent hosts cannot duplicate catalog rows.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732816, 1)", ct);
        try
        {
            var now = clock.GetUtcNow();
            foreach (var definition in catalog.Providers)
                if (!await db.NotificationProviders.AnyAsync(p => p.ProviderCode == definition.Code, ct))
                    db.NotificationProviders.Add(new() { NotificationProviderId = definition.Id, ProviderCode = definition.Code,
                        Name = definition.Name, Channel = definition.Channel, Status = CatalogStatus.INACTIVE });
            foreach (var definition in catalog.Templates)
            {
                var topic = await db.NotificationTopics.SingleOrDefaultAsync(t => t.Code == definition.TopicCode, ct);
                if (topic is null)
                {
                    topic = new() { NotificationTopicId = definition.TopicId, Code = definition.TopicCode,
                        Name = definition.TopicName, IsMandatory = definition.Mandatory, Status = CatalogStatus.ACTIVE };
                    db.NotificationTopics.Add(topic);
                }
                var template = await db.NotificationTemplates.SingleOrDefaultAsync(t => t.Code == definition.Code, ct);
                if (template is null)
                {
                    template = new() { NotificationTemplateId = definition.Id, NotificationTopicId = topic.NotificationTopicId,
                        Code = definition.Code, Name = definition.Name, Status = CatalogStatus.ACTIVE };
                    db.NotificationTemplates.Add(template);
                }
                foreach (var content in definition.Versions)
                    if (!await db.NotificationTemplateVersions.AnyAsync(v => v.NotificationTemplateId == template.NotificationTemplateId &&
                        v.VersionNo == content.Number && v.Channel == content.Channel && v.Locale == content.Locale, ct))
                        db.NotificationTemplateVersions.Add(new() { TemplateVersionId = content.Id, NotificationTemplateId = template.NotificationTemplateId,
                            VersionNo = content.Number, Channel = content.Channel, Locale = content.Locale,
                            SubjectTemplate = content.Subject, BodyTemplate = content.Body, CreatedAt = now });
            }
            // Never seed EmailConfiguration or a secret. Missing SMTP is an expected NOT_CONFIGURED state.
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        finally { db.ChangeTracker.Clear(); }
    }
    private sealed record SeedCatalog(ProviderData[] Providers, TemplateData[] Templates);
    private sealed record ProviderData(Guid Id, string Code, string Name, NotificationChannel Channel);
    private sealed record TemplateData(Guid TopicId, string TopicCode, string TopicName, bool Mandatory,
        Guid Id, string Code, string Name, VersionData[] Versions);
    private sealed record VersionData(Guid Id, int Number, NotificationChannel Channel, string Locale, string? Subject, string Body);
}

public sealed class NotificationSeedStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var seed = scope.ServiceProvider.GetRequiredService<NotificationSeedService>();
        await seed.SeedReferenceAsync(ct);
        await seed.SeedDevelopmentAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
