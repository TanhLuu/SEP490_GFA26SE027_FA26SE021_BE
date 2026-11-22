using System.Text.Json;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.IntegrationEvents;
/// <summary>
/// An association receiving account was submitted for review, approved or rejected. Platform-Tenant turns it into
/// in-app notices (Super Admins for a submission, the association's admins for a decision). Only the last four digits
/// of the account number leave Billing.
/// </summary>
public sealed record PayoutAccountReviewChangedV1(Guid PayoutAccountId, Guid TenantId, string Action, string? BankName, string? AccountLast4, DateTimeOffset OccurredAt);

public static class PayoutAccountEvents
{
    public const string ReviewChanged = "billing.payout_account.review_changed.v1";
    public const string Submitted = "SUBMITTED";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Locked = "LOCKED";
    public const string Unlocked = "UNLOCKED";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static OutboxMessage Changed(PayoutAccount account, string action, DateTimeOffset at) => new()
    {
        EventId = Guid.NewGuid(),
        EventType = ReviewChanged,
        AggregateType = "PayoutAccount",
        AggregateId = account.PayoutAccountId,
        PayloadVersion = 1,
        Payload = JsonSerializer.Serialize(new PayoutAccountReviewChangedV1(account.PayoutAccountId, account.TenantId ?? throw new InvalidOperationException("Only association accounts are reviewed."),
            action, account.BankName, account.AccountNumber is { Length: >= 4 } number ? number[^4..] : null, at), Options),
        OccurredAt = at,
        Status = OutboxStatus.PENDING,
        RetryCount = 0
    };
}
