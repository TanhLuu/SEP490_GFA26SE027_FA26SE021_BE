using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.IntegrationEvents;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Events;

namespace BizConnect.CommunityEvent.Application.Features.Events;

/// <summary>
/// Only the Association Admin records that a collected fee of a cancelled paid event was paid back outside
/// BizConnect: money matters stay with the AA, staff only read the registrations.
/// </summary>
public static class EventFeeRefundRules
{
    public static Guid RequireAdmin(ICommunityAccessAuthorizer authorizer, ICurrentActor actor, Guid tenant)
    {
        EventAccessRules.Manage(authorizer, tenant);
        if (actor.Role != "ASSOCIATION_ADMIN" || actor.AccountId is not { } account)
            throw new ForbiddenException("EVENT_FEE_REFUND_ADMIN_ONLY");
        return account;
    }

    public static async Task<(Event Event, EventRegistration Registration)> PaidRegistrationAsync(IEventStore events, IEventRegistrationStore registrations, Guid tenant, Guid eventId, Guid registrationId, CancellationToken ct)
    {
        var e = await events.FindAsync(tenant, eventId, ct) ?? throw new NotFoundException();
        if (e.Status != EventStatus.CANCELLED || !e.PaymentRequired)
            throw new EventFeeRefundException(409, "EVENT_NOT_CANCELLED_PAID_EVENT");
        var registration = await registrations.RegistrationByIdAsync(eventId, registrationId, ct);
        if (registration?.BillingInvoiceId is null)
            throw new NotFoundException();
        return (e, registration);
    }

    private static readonly System.Globalization.CultureInfo Vietnamese = System.Globalization.CultureInfo.GetCultureInfo("vi-VN");

    /// <summary>
    /// Tells the registrant every change to the refund statement, so the association cannot record or withdraw it
    /// without the company knowing; the company answers through a support request to the association.
    /// </summary>
    public static string RecordedNotice(EventFeePayment payment) =>
        $"Hiệp hội đã ghi nhận hoàn {payment.PaidAmount.ToString("N0", Vietnamese)} đ cho bạn ngày {payment.Refund?.RefundedOn:dd/MM/yyyy}, mã giao dịch {payment.Refund?.Note}. " +
        "Nếu chưa nhận được tiền, mở hóa đơn trong Lịch sử giao dịch để báo hiệp hội.";

    public static string RevokedNotice(string reason, DateTimeOffset at) =>
        $"Hiệp hội đã rút lại ghi nhận hoàn phí lúc {CommunityLifecycleMessages.VietnamTime(at)}. Lý do: {reason}.";
}
