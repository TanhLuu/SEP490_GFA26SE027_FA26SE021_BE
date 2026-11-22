using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;

namespace BizConnect.Notification.Application.Features.EmailTemplates;

public sealed record NewTemplateVersion(string SubjectTemplate, string BodyTemplate);
public sealed record ActivateTemplateVersion(Guid? ExpectedActiveVersionId);
public sealed record TemplateVersionView(Guid TemplateVersionId, int VersionNo, NotificationChannel Channel,
    string? SubjectTemplate, string BodyTemplate, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? ActivatedAt)
{
    public static TemplateVersionView From(NotificationTemplateVersion e) => new(e.TemplateVersionId, e.VersionNo, e.Channel,
        e.SubjectTemplate, e.BodyTemplate, e.IsActive, e.CreatedAt, e.ActivatedAt);
}
public sealed record TemplateView(Guid NotificationTemplateId, string Code, string Name, CatalogStatus Status,
    string[] AllowedPlaceholders, string[] RequiredPlaceholders, TemplateVersionView[] Versions)
{
    public static TemplateView From(NotificationTemplate template, IEnumerable<NotificationTemplateVersion> versions)
    {
        var variables = TemplatePolicy.Variables(template.Code);
        return new(template.NotificationTemplateId, template.Code, template.Name, template.Status, variables.Allowed,
            variables.Required, versions.Select(TemplateVersionView.From).ToArray());
    }
}

/// <summary>E-mail templates and their versions. Only templates that have an e-mail version are visible.</summary>
public interface IEmailTemplateStore
{
    /// <summary>Runs the work in one transaction holding the notification administration lock.</summary>
    Task<T> InLockAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken ct);
    Task<IReadOnlyList<NotificationTemplate>> ListAsync(CancellationToken ct);
    Task<NotificationTemplate?> FindAsync(Guid templateId, CancellationToken ct);
    /// <summary>E-mail versions of the template, newest first.</summary>
    Task<IReadOnlyList<NotificationTemplateVersion>> VersionsAsync(Guid templateId, CancellationToken ct);
    Task<NotificationTemplateVersion?> FindVersionAsync(Guid templateId, Guid versionId, CancellationToken ct);
    Task<NotificationTemplateVersion?> ActiveVersionAsync(Guid templateId, CancellationToken ct);
    void AddVersion(NotificationTemplateVersion version);
    /// <summary>Saves tracked changes; a concurrent change becomes 409 CONCURRENCY_CONFLICT.</summary>
    Task SaveAsync(CancellationToken ct);
}
