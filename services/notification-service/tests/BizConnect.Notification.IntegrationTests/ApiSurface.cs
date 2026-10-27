namespace BizConnect.Notification.IntegrationTests;

// The complete public HTTP surface; a new endpoint must be added here deliberately.
internal static class ApiSurface
{
    public static readonly string[] Paths =
    [
        "/api/internal/tenant-storage/{tenantId}",
        "/api/admin/email-configuration", "/api/admin/email-configuration/activate",
        "/api/admin/email-configuration/deactivate", "/api/admin/email-configuration/test",
        "/api/admin/email-templates", "/api/admin/email-templates/{templateId}",
        "/api/admin/email-templates/{templateId}/versions", "/api/admin/email-templates/{templateId}/versions/{versionId}/activate",
        "/api/admin/fcm-configuration", "/api/admin/fcm-configuration/test",
        "/api/notifications/me/push-configuration", "/api/notifications/me/push-devices", "/api/notifications/me/push-devices/{deviceId}",
        "/api/notifications/me", "/api/notifications/me/{notificationId}", "/api/notifications/me/unread-count",
        "/api/notifications/me/{notificationId}/read", "/api/notifications/me/read-all",
        "/api/system/info"
    ];

    public static string[] Of(System.Text.Json.JsonDocument swagger) =>
        swagger.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    public static string[] Expected => Paths.Order(StringComparer.Ordinal).ToArray();
}

// Created by migration 20261015020523_AddStaffWelcomeTemplate in every environment, before any seed runs.
internal static class MigrationCatalog
{
    public const string Topic = "ASSOCIATION_STAFF_WELCOME";
}

// Counts of the embedded reference seed (which also contains the migration-owned staff template).
internal static class ReferenceCatalog
{
    private static readonly System.Text.Json.JsonElement Templates = Load();
    /// <summary>Id of the first seeded template, used to collide a seed run.</summary>
    public static Guid FirstTemplateId => Templates[0].GetProperty("id").GetGuid();
    public static int TemplateCount => Templates.GetArrayLength();
    public static int Versions => Templates.EnumerateArray().Sum(t => t.GetProperty("versions").GetArrayLength());

    private static System.Text.Json.JsonElement Load()
    {
        var assembly = typeof(BizConnect.Notification.Infrastructure.Persistence.NotificationSeedService).Assembly;
        using var stream = assembly.GetManifestResourceStream(assembly.GetName().Name + ".Persistence.SeedData.reference-catalog.json")!;
        return System.Text.Json.JsonDocument.Parse(stream).RootElement.GetProperty("templates").Clone();
    }
}
