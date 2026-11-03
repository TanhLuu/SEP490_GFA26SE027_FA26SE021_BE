using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.IntegrationEvents;
public interface IMembershipNotificationSender
{
    Task SendInAppAsync(InAppNotice notice, CancellationToken ct);
    /// <summary>Renewal reminder email per owner; the request id is stable so a retry is not re-sent as a new email.</summary>
    Task SendRenewalEmailAsync(Guid requestId, CompanyOwnerRecipient owner, string companyName, DateTimeOffset endsAt, CancellationToken ct);
}
