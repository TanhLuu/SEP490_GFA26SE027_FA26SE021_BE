using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Application.Features.TenantOperations;
/// <summary>What must be settled before an association closes. The admin page lists it and the close command enforces it,
/// from the same rules.</summary>
public sealed class TenantClosingCheck(ITenantLifecycleFacts facts, IUnappliedPayments payments)
{
    public async Task RequireClearAsync(Tenant tenant, CancellationToken ct)
    {
        var community = facts.CommunityAsync(tenant.TenantId, ct);
        var billing = facts.BillingAsync(tenant.TenantId, ct);
        await Task.WhenAll(community, billing);
        if (await community is not { } activity || await billing is not { } money)
            throw new ServiceUnavailableException("Chưa kiểm tra được sự kiện hoặc hóa đơn của hiệp hội nên chưa thể đóng. Vui lòng thử lại.");
        Refuse(Blockers(activity, money));
    }

    /// <summary>The part only Platform knows, checked again under the tenant lock.</summary>
    public async Task RequirePlatformClearAsync(Tenant locked, CancellationToken ct) =>
        Refuse(PlatformBlockers(locked.Subscriptions, (await payments.ListAsync(locked.TenantId, ct)).Count));

    private static void Refuse(IReadOnlyList<TenantLifecycleItem> blockers)
    {
        if (blockers.Count > 0)
            throw new ConflictException("Chưa thể đóng hiệp hội. " + string.Join(" ", blockers.Select(x => x.Message)), "TENANT_CLOSING_BLOCKED");
    }

    public static IReadOnlyList<TenantLifecycleItem> Blockers(TenantCommunityFacts? community, TenantBillingFacts? billing)
    {
        var items = new List<TenantLifecycleItem>();
        void Add(string code, int count, string message)
        {
            if (count > 0)
                items.Add(new(code, count, message));
        }

        if (community is not null)
        {
            Add("RUNNING_EVENTS", community.RunningEvents, $"{community.RunningEvents} sự kiện đang diễn ra.");
            Add("AWAITING_OUTCOME_EVENTS", community.AwaitingOutcomeEvents, $"{community.AwaitingOutcomeEvents} sự kiện chờ xác nhận đã tổ chức hay chưa.");
            Add("UNSETTLED_PAID_EVENTS", community.UnsettledPaidEvents, $"{community.UnsettledPaidEvents} sự kiện đã thu phí chưa kết thúc; chờ kết thúc, hoặc hủy rồi ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài).");
            Add("UNRECORDED_REFUNDS", community.UnrecordedRefunds, $"{community.UnrecordedRefunds} khoản phí sự kiện chưa ghi nhận hoàn phí (hiệp hội tự chuyển khoản bên ngoài).");
        }

        if (billing is not null)
        {
            Add("PENDING_INVOICES", billing.PendingInvoices, $"{billing.PendingInvoices} hóa đơn còn chờ thanh toán; hóa đơn của hội viên tự hủy khi quá hạn.");
            Add("UNRECONCILED_PAYMENTS", billing.UnreconciledPayments, $"{billing.UnreconciledPayments} khoản tiền đã nhận cần đối soát.");
        }

        return items;
    }

    public static IReadOnlyList<TenantLifecycleItem> PlatformBlockers(IEnumerable<TenantSubscription> subscriptions, int unappliedPayments)
    {
        var items = new List<TenantLifecycleItem>();
        var unpaid = subscriptions.Count(x => x.Status == TenantSubscriptionStatus.PENDING_PAYMENT && x.BillingInvoiceId is null);
        if (unpaid > 0)
            items.Add(new("UNPAID_SUBSCRIPTION", unpaid, "Còn yêu cầu mua gói nền tảng chưa thanh toán; hủy yêu cầu trước."));
        if (unappliedPayments > 0)
            items.Add(new("UNAPPLIED_SUBSCRIPTION_PAYMENTS", unappliedPayments, $"{unappliedPayments} khoản thanh toán gói nền tảng cần đối soát."));
        return items;
    }
}

/// <param name="Code">Stable code the page can link to the place where the item is settled.</param>
public sealed record TenantLifecycleItem(string Code, int Count, string Message);
