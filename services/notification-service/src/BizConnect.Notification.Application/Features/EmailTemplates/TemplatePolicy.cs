using System.Text.RegularExpressions;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailDeliveries;

namespace BizConnect.Notification.Application.Features.EmailTemplates;

public static class TemplatePolicy
{
    public static (string[] Allowed, string[] Required) Variables(string code) => code switch
    {
        // Email verification sends a 6-digit code to type in the app or on the Web (no link).
        "EMAIL_VERIFICATION_EMAIL" => (["displayName", "code", "expiresAt"], ["code", "expiresAt"]),
        // Password reset sends the 6-digit code and a Web link with it filled in.
        "PASSWORD_RESET_EMAIL" => (["displayName", "code", "actionUrl", "expiresAt"], ["code", "actionUrl", "expiresAt"]),
        "ASSOCIATION_ADMIN_WELCOME_EMAIL" => (["displayName", "temporaryPassword", "actionUrl"], ["temporaryPassword", "actionUrl"]),
        "ASSOCIATION_STAFF_WELCOME_EMAIL" => (["displayName", "temporaryPassword", "actionUrl", "roleName", "inviterDisplayName"], ["temporaryPassword", "actionUrl"]),
        "MEMBERSHIP_INVITATION_EMAIL" => (["displayName", "actionUrl", "companyName"], ["actionUrl", "companyName"]),
        "MEMBERSHIP_RENEWAL_REMINDER_EMAIL" => (["displayName", "actionUrl", "companyName", "expiresAt"], ["actionUrl", "companyName", "expiresAt"]),
        "DEMO_NOTICE" => (["displayName"], []),
        _ => ([], [])
    };
    public static void Validate(string code, NewTemplateVersion request)
    {
        if (string.IsNullOrWhiteSpace(request.SubjectTemplate) || request.SubjectTemplate.Length > 300 || request.SubjectTemplate.Any(char.IsControl) ||
            string.IsNullOrWhiteSpace(request.BodyTemplate) || request.BodyTemplate.Length > 100000)
            throw new AdminFault(400, "EMAIL_TEMPLATE_INVALID");
        var policy = Variables(code);
        var content = request.SubjectTemplate + "\n" + request.BodyTemplate;
        var matches = Regex.Matches(content, "\\{\\{([a-zA-Z][a-zA-Z0-9]*)\\}\\}");
        var residue = Regex.Replace(content, "\\{\\{([a-zA-Z][a-zA-Z0-9]*)\\}\\}", "");
        var names = matches.Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
        if (residue.Contains('{') || residue.Contains('}') || names.Any(n => !policy.Allowed.Contains(n, StringComparer.Ordinal)) ||
            policy.Required.Any(n => !names.Contains(n))) throw new AdminFault(400, "TEMPLATE_PLACEHOLDER_INVALID");
        SafeTemplateRenderer.ValidateMarkup(request.SubjectTemplate, request.BodyTemplate);
    }
}
