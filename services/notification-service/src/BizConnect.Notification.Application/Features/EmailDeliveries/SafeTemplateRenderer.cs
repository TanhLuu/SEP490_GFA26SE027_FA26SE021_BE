using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using BizConnect.Notification.Application.Common;
using BizConnect.Notification.Application.Features.EmailTemplates;

namespace BizConnect.Notification.Application.Features.EmailDeliveries;

public sealed class SafeTemplateRenderer(bool allowDevelopmentLoopbackHttp = false)
{
    public void ValidateRequest(EmailDeliveryRequest request) => DeliveryPolicy.ValidateRequest(request, allowDevelopmentLoopbackHttp);
    private static readonly Regex Placeholder = new("\\{\\{([a-zA-Z][a-zA-Z0-9]*)\\}\\}", RegexOptions.CultureInvariant);

    public TransientEmail Render(ActiveEmailTemplate template, EmailDeliveryRequest request)
    {
        TemplatePolicy.Validate(template.Code, new(template.Subject, template.Body));
        var variables = ValidateVariables(template.Code, request.TemplateVariables, allowDevelopmentLoopbackHttp);
        var referenced = Placeholder.Matches(template.Subject + "\n" + template.Body).Select(m => m.Groups[1].Value);
        if (referenced.Any(name => !variables.ContainsKey(name))) Invalid();
        var subject = ReplaceBounded(template.Subject, variables, 300);
        if (subject.Length > 300 || subject.Any(char.IsControl)) Invalid();
        // Encode every replacement, not the trusted persisted HTML markup. URL values are validated before attribute encoding.
        var encoded = variables.ToDictionary(pair => pair.Key, pair => HtmlEncoder.Default.Encode(pair.Value), StringComparer.Ordinal);
        var body = ReplaceBounded(template.Body, encoded, 200000);
        return new(request.RecipientEmail, request.RecipientDisplayName, subject, body);
    }
    internal static IReadOnlyDictionary<string, string> ValidateVariables(string templateCode, IReadOnlyList<EmailVariable> supplied, bool allowDevelopmentLoopbackHttp = false)
    {
        var policy = TemplatePolicy.Variables(templateCode);
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var variable in supplied)
        {
            if (variable is null || !policy.Allowed.Contains(variable.Name, StringComparer.Ordinal) || variable.Value is null ||
                !variables.TryAdd(variable.Name, ValidateValue(variable.Name, variable.Value, allowDevelopmentLoopbackHttp))) Invalid();
        }
        if (policy.Required.Any(name => !variables.ContainsKey(name))) Invalid();
        return variables;
    }
    private static string ValidateValue(string name, string value, bool allowDevelopmentLoopbackHttp)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsControl) || value.Contains("{{", StringComparison.Ordinal) || value.Contains("}}", StringComparison.Ordinal)) Invalid();
        if (name == "actionUrl")
        {
            if (value.Length > 4096 || value.Any(char.IsWhiteSpace) || value.Contains("%0d", StringComparison.OrdinalIgnoreCase) ||
                value.Contains("%0a", StringComparison.OrdinalIgnoreCase) || !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                !(uri.Scheme == Uri.UriSchemeHttps || allowDevelopmentLoopbackHttp && uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp) || string.IsNullOrEmpty(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo)) Invalid();
            return value;
        }
        if (name == "code" && !Regex.IsMatch(value, "^[0-9]{6}$")) Invalid();
        if (value.Length > (name switch { "expiresAt" => 120, "reason" => 2000, _ => 256 })) Invalid();
        return value;
    }
    public static void ValidateMarkup(string subject, string body)
    {
        // A small passive HTML subset: no executable contexts, event attributes, active elements or unsafe URI schemes.
        if (subject.Contains("{{actionUrl}}", StringComparison.Ordinal) ||
            Regex.IsMatch(body, "<\\s*(script|style|iframe|object|embed|svg|math|form|input|button|link|meta|base|textarea)\\b", RegexOptions.IgnoreCase) ||
            Regex.IsMatch(body, "\\bon[a-z]+\\s*=|(?:javascript|vbscript|data)\\s*:", RegexOptions.IgnoreCase))
            throw new AdminFault(400, "EMAIL_TEMPLATE_INVALID");
        foreach (Match match in Placeholder.Matches(body))
        {
            var opening = body.LastIndexOf('<', match.Index);
            if (opening <= body.LastIndexOf('>', match.Index)) continue;
            var tag = body[opening..match.Index];
            // Only a URL may occupy a whole quoted href on an anchor. Text substitutions inside attributes are rejected.
            var href = Regex.Match(tag, "^<a\\b[^<>]*\\bhref\\s*=\\s*([\"'])$", RegexOptions.IgnoreCase);
            var end = match.Index + match.Length;
            if (match.Groups[1].Value != "actionUrl" || !href.Success || end >= body.Length || body[end] != href.Groups[1].Value[0])
                throw new AdminFault(400, "EMAIL_TEMPLATE_INVALID");
        }
    }
    private static string ReplaceBounded(string input, IReadOnlyDictionary<string, string> values, int maximum)
    {
        long length = input.Length;
        foreach (Match match in Placeholder.Matches(input))
        {
            length += values[match.Groups[1].Value].Length - match.Length;
            if (length > maximum) Invalid();
        }
        return Placeholder.Replace(input, match => values[match.Groups[1].Value]);
    }
    private static void Invalid() => throw new AdminFault(400, "EMAIL_TEMPLATE_VARIABLE_INVALID");
}
