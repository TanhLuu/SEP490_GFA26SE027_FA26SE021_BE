using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Application.Features.Registrations;
using BizConnect.CompanyMembership.Domain.Enums;
namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
/// <summary>What became of one request id: accepted by the mail server; failed by this very call; or already failed (or lost
/// with a stopped Notification) in an earlier call, so a new request id may be used at once.</summary>
public enum RegistrationEmailOutcome { Sent, Failed, FailedEarlier }
public interface IMembershipNotificationSender
{
    Task SendInAppAsync(InAppNotice notice, CancellationToken ct);
    /// <summary>Renewal reminder email per owner; the request id is stable so a retry is not re-sent as a new email.</summary>
    Task SendRenewalEmailAsync(Guid requestId, CompanyOwnerRecipient owner, string companyName, DateTimeOffset endsAt, CancellationToken ct);
    /// <summary>Registration result email. Throws 503 while the result of this request id is not known (lost answer, still
    /// being sent): ask again with the same id, it is not sent twice. Throws 400 when the mail server refused the message for good.</summary>
    Task<RegistrationEmailOutcome> SendRegistrationEmailAsync(Guid requestId, RegistrationApplicant applicant, string companyName, BusinessRegistrationStatus status, string? reason, CancellationToken ct);
}
