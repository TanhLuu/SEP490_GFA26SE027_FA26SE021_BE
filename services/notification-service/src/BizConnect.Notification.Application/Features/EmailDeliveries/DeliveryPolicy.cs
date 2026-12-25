using System.Net.Mail;
using BizConnect.Notification.Application.Common;

namespace BizConnect.Notification.Application.Features.EmailDeliveries;

public static class DeliveryPolicy
{
    public static string PersistedCode(string logicalCode) => logicalCode switch
    {
        "EMAIL_VERIFICATION" => "EMAIL_VERIFICATION_EMAIL",
        "ASSOCIATION_ADMIN_WELCOME" => "ASSOCIATION_ADMIN_WELCOME_EMAIL",
        "ASSOCIATION_STAFF_WELCOME" => "ASSOCIATION_STAFF_WELCOME_EMAIL",
        "ACCOUNT_HANDOVER" => "ACCOUNT_HANDOVER_EMAIL",
        "MFA_RESET" => "MFA_RESET_EMAIL",
        "PASSWORD_RESET" => "PASSWORD_RESET_EMAIL",
        "MEMBERSHIP_RENEWAL_REMINDER" => "MEMBERSHIP_RENEWAL_REMINDER_EMAIL",
        "BUSINESS_REGISTRATION_APPROVED" => "BUSINESS_REGISTRATION_APPROVED_EMAIL",
        "BUSINESS_REGISTRATION_MORE_INFO" => "BUSINESS_REGISTRATION_MORE_INFO_EMAIL",
        "BUSINESS_REGISTRATION_CANCELLED" => "BUSINESS_REGISTRATION_CANCELLED_EMAIL",
        _ => throw new AdminFault(400, "EMAIL_TEMPLATE_NOT_SUPPORTED")
    };
    public static void ValidateRequest(EmailDeliveryRequest request, bool allowDevelopmentLoopbackHttp = false)
    {
        PersistedCode(request.TemplateCode);
        if (request.RequestId == Guid.Empty || request.RecipientAccountId == Guid.Empty ||
            request.RecipientAccountId is null || request.CorrelationId == Guid.Empty ||
            !ValidAddress(request.RecipientEmail) ||
            request.RecipientDisplayName is not null && (request.RecipientDisplayName.Length > 256 || request.RecipientDisplayName.Any(char.IsControl)) ||
            request.TemplateVariables is null || request.TemplateVariables.Count > 8)
            throw new AdminFault(400, "EMAIL_DELIVERY_INVALID");
        SafeTemplateRenderer.ValidateVariables(PersistedCode(request.TemplateCode), request.TemplateVariables, allowDevelopmentLoopbackHttp);
    }
    public static bool ValidAddress(string? value) => !string.IsNullOrWhiteSpace(value) && value.Length <= 320 &&
        !value.Any(char.IsControl) && MailAddress.TryCreate(value, out var parsed) && parsed.Address == value;
}
