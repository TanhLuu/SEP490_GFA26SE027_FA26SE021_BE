using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;
using BizConnect.Notification.Domain.Rules;
using BizConnect.Notification.Domain.Entities;
using BizConnect.Notification.Domain.Enums;
using BizConnect.Notification.Application.Common;

namespace BizConnect.Notification.Application.Features.EmailConfigurations;

public static class EmailConfigurationRules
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
