using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;
using BizConnect.Notification.Domain;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Application.EmailDelivery;

namespace BizConnect.Notification.Application.Administration;

public static class AdminValidation
{
    public static void Configuration(EmailConfiguration e)
    {
        try { NotificationRules.Validate(e); }
        catch (ArgumentException) { throw new AdminFault(400, "EMAIL_CONFIGURATION_INVALID"); }
        if (!Host(e.SmtpHost) || e.AuthType == EmailAuthType.OAUTH2) Invalid();
        if (e.FromDisplayName.Any(char.IsControl) || e.Username?.Any(char.IsControl) == true ||
            !Address(e.FromEmail) || e.ReplyToEmail is not null && !Address(e.ReplyToEmail)) Invalid();
        if (e.AuthType != EmailAuthType.NONE && (string.IsNullOrWhiteSpace(e.Username) || e.CredentialCiphertext is null))
            throw new AdminFault(400, "EMAIL_CREDENTIAL_REQUIRED");
    }
    public static void Replacement(string? value)
    {
        if (string.IsNullOrEmpty(value)) return;
        // Null/empty preserves the saved credential. Never trim a replacement password or accept UI masks.
        if (string.IsNullOrWhiteSpace(value) || value.Length > 4096 || value.All(c => c is '*' or '•' or '●'))
            throw new AdminFault(400, "EMAIL_CONFIGURATION_INVALID");
    }
    public static void RawConfiguration(SaveEmailConfiguration request)
    {
        if (new[] { request.SmtpHost, request.Username, request.FromEmail, request.FromDisplayName, request.ReplyToEmail }
            .Any(v => v?.Any(char.IsControl) == true)) Invalid();
        if (!Host(request.SmtpHost?.Trim()) ||
            request.SmtpPort is < 1 or > 65535 || !Enum.IsDefined(request.SecurityMode) || !Enum.IsDefined(request.AuthType) || request.AuthType == EmailAuthType.OAUTH2 ||
            string.IsNullOrWhiteSpace(request.FromDisplayName) || request.FromDisplayName.Length > 150 ||
            string.IsNullOrWhiteSpace(request.FromEmail) || request.FromEmail.Length > 320 || !Address(request.FromEmail.Trim()) ||
            request.Username?.Length > 320 || request.ReplyToEmail is not null &&
            (request.ReplyToEmail.Length > 320 || !Address(request.ReplyToEmail.Trim()))) Invalid();
    }
    private static bool Address(string value) => !value.Any(char.IsControl) && MailAddress.TryCreate(value, out var email) && email.Address == value;
    private static bool Host(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 255 || value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c))) return false;
        // SUPER_ADMIN may choose private corporate SMTP. Validate syntax, not network location.
        // Numeric IPv4 must have four valid octets; reject shortened/nonstandard integer address notation.
        if (IPAddress.TryParse(value, out var address))
            return address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
                ? !value.Contains('%') && !value.Contains('[') && !value.Contains(']')
                : value.Split('.') is { Length: 4 } octets && octets.All(part => part.Length is >= 1 and <= 3 && part.All(char.IsAsciiDigit));
        if (value.All(c => char.IsAsciiDigit(c) || c == '.')) return false;
        return value.Split('.').All(label => label.Length is >= 1 and <= 63 &&
            Regex.IsMatch(label, "^[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?$"));
    }
    private static void Invalid() => throw new AdminFault(400, "EMAIL_CONFIGURATION_INVALID");
}

public static class TemplatePolicy
{
    public static (string[] Allowed, string[] Required) Variables(string code) => code switch
    {
        "EMAIL_VERIFICATION_EMAIL" or "PASSWORD_RESET_EMAIL" => (["displayName", "actionUrl", "expiresAt"], ["actionUrl", "expiresAt"]),
        // IAM owns inviter/role metadata, not Association names. Preserve legacy placeholders without inventing a name.
        "ASSOCIATION_STAFF_INVITATION_EMAIL" => (["displayName", "actionUrl", "expiresAt", "associationName", "roleName", "inviterDisplayName"], ["actionUrl", "expiresAt"]),
        "MEMBERSHIP_INVITATION_EMAIL" => (["displayName", "actionUrl", "companyName"], ["actionUrl", "companyName"]),
        "DEMO_NOTICE" => (["displayName"], []),
        _ => ([], [])
    };
    public static void Validate(string code, NewTemplateVersion request)
    {
        if (string.IsNullOrWhiteSpace(request.Locale) || request.Locale.Length > 20 ||
            !Regex.IsMatch(request.Locale, "^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$") ||
            string.IsNullOrWhiteSpace(request.SubjectTemplate) || request.SubjectTemplate.Length > 300 || request.SubjectTemplate.Any(char.IsControl) ||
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
