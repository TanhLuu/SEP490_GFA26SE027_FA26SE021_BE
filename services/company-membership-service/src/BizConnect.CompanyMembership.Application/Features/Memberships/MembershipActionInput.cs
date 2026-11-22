using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships;
public sealed class MembershipActionInput : VersionCommand
{
    [Required, StringLength(2000)]
    public string Reason { get; init; } = "";

    /// <summary>
    /// Termination only: void the member's unpaid package purchases first (Billing refuses once money
    /// arrived), then terminate. Without it an open purchase blocks the change with
    /// MEMBERSHIP_PAYMENT_IN_PROGRESS. Ignored when suspending.
    /// </summary>
    public bool CancelPendingPurchase { get; init; }
}
