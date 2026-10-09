using System.Net.Mail;
using System.Text.RegularExpressions;
using BizConnect.Notification.Application.Administration;

namespace BizConnect.Notification.Application.EmailDelivery;

public static class DeliveryPolicy
{
    public static string PersistedCode(string logicalCode) => logicalCode switch
    {
        "EMAIL_VERIFICATION" => "EMAIL_VERIFICATION_EMAIL",
        "PASSWORD_RESET" => "PASSWORD_RESET_EMAIL",
        "ASSOCIATION_STAFF_INVITATION" => "ASSOCIATION_STAFF_INVITATION_EMAIL",
        "MEMBERSHIP_INVITATION" => "MEMBERSHIP_INVITATION_EMAIL",
        _ => throw new AdminFault(400, "EMAIL_TEMPLATE_NOT_SUPPORTED")
    };
    public static void ValidateRequest(EmailDeliveryRequest request, bool allowDevelopmentLoopbackHttp = false)
    {
        PersistedCode(request.TemplateCode);
        if (request.RequestId == Guid.Empty || request.RecipientAccountId == Guid.Empty ||
            request.RecipientAccountId is null && request.TemplateCode != "ASSOCIATION_STAFF_INVITATION" || request.CorrelationId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.Locale) || request.Locale.Length > 20 ||
            !Regex.IsMatch(request.Locale, "^[a-zA-Z]{2,3}(-[a-zA-Z0-9]{2,8})*$") || !ValidAddress(request.RecipientEmail) ||
            request.RecipientDisplayName is not null && (request.RecipientDisplayName.Length > 256 || request.RecipientDisplayName.Any(char.IsControl)) ||
            request.TemplateVariables is null || request.TemplateVariables.Count > 8)
            throw new AdminFault(400, "EMAIL_DELIVERY_INVALID");
        SafeTemplateRenderer.ValidateVariables(PersistedCode(request.TemplateCode), request.TemplateVariables, allowDevelopmentLoopbackHttp);
    }
    public static bool ValidAddress(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 320 &&
        !value.Any(char.IsControl) && MailAddress.TryCreate(value, out var parsed) && parsed.Address == value;
}
