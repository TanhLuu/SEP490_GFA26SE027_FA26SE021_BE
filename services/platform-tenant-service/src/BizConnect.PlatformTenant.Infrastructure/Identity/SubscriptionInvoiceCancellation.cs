using System.Net;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Integration;

namespace BizConnect.PlatformTenant.Infrastructure.Identity;

public sealed class SubscriptionInvoiceCancellation(PlatformMachineClient billing) : ISubscriptionInvoiceCancellation
{
    public async Task CancelAsync(PlatformSubscriptionInvoiceRequested source, string reason, CancellationToken ct)
    {
        try
        {
            // Reuse the immutable source request. A delayed creation outbox can only
            // replay this same invoice; it cannot issue a fresh invoice after cancellation.
            await billing.SendAsync("Billing", HttpMethod.Post, "api/internal/billing/platform-subscription-invoices", source.TenantId,
                "billing.platform-subscription.create", new { source.SubscriptionId, source.TenantId, source.PlanVersionId,
                    source.Amount, source.BillingPeriod, source.Operation, DueAt = SubscriptionPaymentDeadline.DueAt(source.OccurredAt) }, ct);
            var result = await billing.SendAsync("Billing", HttpMethod.Post,
                $"api/internal/billing/platform-subscription-invoices/by-source/{source.SubscriptionId:D}/cancel?tenantId={source.TenantId:D}",
                source.TenantId, "billing.platform-subscription.read billing.platform-subscription.cancel",
                new { ClientRequestId = source.SubscriptionId, Reason = reason }, ct);
            if (!result.TryGetProperty("status", out var status) || status.GetString() != "VOID")
                throw new ServiceUnavailableException("Billing has not confirmed invoice cancellation.");
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.Conflict)
        { throw new ConflictException("Chưa thể hủy kỳ: hóa đơn đã thu tiền hoặc chưa xác nhận đóng thanh toán. Kiểm tra hóa đơn trước khi thử lại."); }
        catch (HttpRequestException)
        { throw new ServiceUnavailableException("Chưa hủy được hóa đơn tại Billing. Kỳ đăng ký chưa được hủy; vui lòng thử lại."); }
    }
}
