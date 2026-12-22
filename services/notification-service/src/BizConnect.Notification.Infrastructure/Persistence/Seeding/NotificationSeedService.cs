using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.Notification.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.Notification.Infrastructure.Persistence.Seeding;

/// <summary>
/// Create-missing-only seed of the system email templates, checked on every start so a release's new templates and
/// shipped versions reach existing databases; administrator edits, content history and deliberately disabled
/// templates survive restarts.
/// </summary>
public sealed class NotificationSeedService(NotificationDbContext db, TimeProvider clock)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Reference initializers share a transaction-scoped DB lock; concurrent hosts cannot duplicate catalog rows.
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(194732816, 1)", ct);
        try
        {
            const string file = "reference-catalog.json";
            var assembly = typeof(NotificationSeedService).Assembly;
            await using var input = assembly.GetManifestResourceStream(assembly.GetName().Name + ".Persistence.Seeding." + file)
                ?? throw new InvalidOperationException("Notification seed data resource is missing.");
            var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
            options.Converters.Add(new JsonStringEnumConverter());
            var catalog = await JsonSerializer.DeserializeAsync<SeedCatalog>(input, options, ct)
                ?? throw new InvalidOperationException("Notification seed data is invalid.");
            var now = clock.GetUtcNow();
            foreach (var definition in catalog.Templates)
            {
                var template = await db.NotificationTemplates.SingleOrDefaultAsync(t => t.Code == definition.Code, ct);
                if (template is null)
                {
                    template = new() { NotificationTemplateId = definition.Id, TopicCode = definition.TopicCode,
                        Code = definition.Code, Name = definition.Name, Status = CatalogStatus.ACTIVE };
                    db.NotificationTemplates.Add(template);
                }
                var versions = await db.NotificationTemplateVersions.Where(v => v.NotificationTemplateId == template.NotificationTemplateId).ToListAsync(ct);
                foreach (var content in definition.Versions)
                    if (!versions.Any(v => v.VersionNo == content.Number && v.Channel == content.Channel))
                    {
                        var version = new BizConnect.Notification.Domain.Entities.NotificationTemplateVersion { TemplateVersionId = content.Id, NotificationTemplateId = template.NotificationTemplateId,
                            VersionNo = content.Number, Channel = content.Channel,
                            SubjectTemplate = content.Subject, BodyTemplate = content.Body, CreatedAt = now };
                        db.NotificationTemplateVersions.Add(version);
                        versions.Add(version);
                    }
                foreach (var channel in definition.Versions.GroupBy(v => v.Channel))
                {
                    var latest = channel.OrderByDescending(v => v.Number).First();
                    var target = versions.SingleOrDefault(v => v.TemplateVersionId == latest.Id);
                    var active = versions.SingleOrDefault(v => v.Channel == channel.Key && v.IsActive);
                    // Only an untouched shipped version is upgraded; custom active content is never replaced.
                    var shipped = active is null ? null : definition.Versions.SingleOrDefault(v => v.Id == active.TemplateVersionId);
                    var upgrade = active is not null && shipped is not null && active.SubjectTemplate == shipped.Subject && active.BodyTemplate == shipped.Body;
                    if (target is null || target.IsActive || (active is not null && !upgrade)) continue;
                    if (active is null && versions.Any(v => v.Channel == channel.Key && v.ActivatedAt is not null)) continue;
                    if (active is not null) active.IsActive = false;
                    // Release the unique active-version slot before activating the new shipped version.
                    await db.SaveChangesAsync(ct);
                    target.IsActive = true;
                    target.ActivatedAt ??= now < target.CreatedAt ? target.CreatedAt : now;
                }
            }
            // Membership invitations are told in the app now; keep the old e-mail template and its history, but out of use.
            foreach (var retired in await db.NotificationTemplates.Where(t => t.Code == "MEMBERSHIP_INVITATION_EMAIL" && t.Status == CatalogStatus.ACTIVE).ToListAsync(ct))
                retired.Status = CatalogStatus.INACTIVE;
            // Never seed EmailConfiguration or a secret. Missing SMTP is an expected NOT_CONFIGURED state.
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        finally { db.ChangeTracker.Clear(); }
    }
    private sealed record SeedCatalog(TemplateData[] Templates);
    private sealed record TemplateData(string TopicCode,
        Guid Id, string Code, string Name, VersionData[] Versions);
    private sealed record VersionData(Guid Id, int Number, NotificationChannel Channel, string? Subject, string Body);
}

public sealed class NotificationSeedStartup(IServiceScopeFactory scopes) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var seed = scope.ServiceProvider.GetRequiredService<NotificationSeedService>();
        await seed.SeedAsync(ct);
    }
    public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
}
