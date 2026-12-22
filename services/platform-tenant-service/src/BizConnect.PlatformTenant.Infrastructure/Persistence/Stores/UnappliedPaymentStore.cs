using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.BillingInbox.Commands.ProcessBillingInbox;
using BizConnect.PlatformTenant.Application.Features.TenantOperations;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
/// <summary>The confirmed package payments left FAILED in the Billing inbox. The inbox row stays the evidence: settling
/// one outside the system only marks it. Both actions hold the event's <see cref="BillingInboxLease"/>, so of several
/// people, or a person and the retry worker, only one takes effect.</summary>
public sealed class UnappliedPaymentStore(PlatformTenantDbContext db, IServiceScopeFactory scopes) : IUnappliedPayments
{
    public const string RequiresReview = "BILLING_EVENT_REQUIRES_REVIEW", Deferred = "BILLING_EVENT_DEFERRED", Settled = "BILLING_EVENT_SETTLED_OUTSIDE";
    public const int NoAutomaticRetry = 8;
    private const string AlreadyHandledCode = "CONCURRENCY_CONFLICT";

    public async Task<IReadOnlyList<UnappliedPayment>> ListAsync(Guid tenantId, CancellationToken ct) =>
        (await Open(db).OrderBy(x => x.OccurredAt).ToArrayAsync(ct)).Select(x => Read(x, tenantId)).OfType<UnappliedPayment>().ToArray();

    public async Task ApplyAsync(Guid tenantId, Guid eventId, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var own = scope.ServiceProvider.GetRequiredService<PlatformTenantDbContext>();
        await using var lease = await BillingInboxLease.TryAcquireAsync(own, eventId, ct) ?? throw InProgress();
        var row = await FindAsync(own, tenantId, eventId, ct);
        try
        {
            await scope.ServiceProvider.GetRequiredService<BillingInvoiceEvents>()
                .ProcessAsync(JsonSerializer.Deserialize<BillingInvoiceEnvelope>(row.Payload, BillingInvoiceEnvelope.Json)!, ct, operatorAttempt: true);
        }
        catch (Exception error)when (ProcessBillingInboxCommandHandler.IsPermanent(error) && error.InnerException is not DbUpdateException)
        {
            await RecordAsync(NoAutomaticRetry, RequiresReview);
            throw new ConflictException("Chưa ghi được khoản tiền vào gói: kỳ gói đã hủy hoặc không còn khớp. Xử lý bên ngoài rồi đánh dấu đã xử lý.", "SUBSCRIPTION_PAYMENT_NOT_APPLICABLE");
        }
        catch (Exception error)when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // Nothing was applied. The event keeps the state it had, so an attempt by a person neither starts nor ends the automatic ones.
            await RecordAsync(row.RetryCount, row.LastError);
            throw new ServiceUnavailableException("Chưa ghi được khoản tiền vào gói vì hệ thống tạm gián đoạn. Vui lòng thử lại.");
        }

        Task<int> RecordAsync(int retries, string? error) => Open(own).Where(x => x.EventId == eventId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, retries).SetProperty(x => x.LastError, error), CancellationToken.None);
    }

    public async Task SettleAsync(Guid tenantId, Guid eventId, Guid actorId, string note, DateTimeOffset now, CancellationToken ct)
    {
        await using var lease = await BillingInboxLease.TryAcquireAsync(db, eventId, ct) ?? throw InProgress();
        await FindAsync(db, tenantId, eventId, ct);
        var mark = $"{Settled} {JsonSerializer.Serialize(new { actorId, at = now, note })}";
        if (await Open(db).Where(x => x.EventId == eventId).ExecuteUpdateAsync(s => s.SetProperty(x => x.RetryCount, NoAutomaticRetry).SetProperty(x => x.LastError, mark), ct) == 0)
            throw AlreadyHandled();
    }

    public static bool IsSettled(InboxMessage row) => row.LastError?.StartsWith(Settled, StringComparison.Ordinal) == true;
    public static ConflictException AlreadyHandled() => new("Khoản tiền vừa được xử lý. Tải lại danh sách.", AlreadyHandledCode);
    private static ConflictException InProgress() => new("Khoản tiền đang được xử lý ở nơi khác. Tải lại danh sách sau ít giây.", AlreadyHandledCode);

    private static async Task<InboxMessage> FindAsync(PlatformTenantDbContext db, Guid tenantId, Guid eventId, CancellationToken ct)
    {
        if (await Payments(db).SingleOrDefaultAsync(x => x.EventId == eventId, ct) is not { } row || Read(row, tenantId) is null)
            throw new NotFoundException("Không tìm thấy khoản tiền cần đối soát của hiệp hội.");
        return row.Status == InboxMessageStatus.FAILED && !IsSettled(row) ? row : throw AlreadyHandled();
    }

    private static IQueryable<InboxMessage> Payments(PlatformTenantDbContext db) => db.InboxMessages.AsNoTracking()
        .Where(x => x.EventType == BillingInvoiceEnvelope.Type && x.ProducerService == "billing-payment-service");
    private static IQueryable<InboxMessage> Open(PlatformTenantDbContext db) => Payments(db)
        .Where(x => x.Status == InboxMessageStatus.FAILED && (x.LastError == null || !x.LastError.StartsWith(Settled)));

    /// <summary>The payment, or null when the event is about another association or is not a confirmed package payment.</summary>
    private static UnappliedPayment? Read(InboxMessage row, Guid tenantId)
    {
        var payment = PaidSubscription(row.Payload);
        return payment is { } paid && paid.TenantId == tenantId ? new(row.EventId, paid.InvoiceId, paid.SubscriptionId, row.OccurredAt, row.ReceivedAt) : null;
    }

    public static (Guid TenantId, Guid InvoiceId, Guid SubscriptionId)? PaidSubscription(string payload)
    {
        try
        {
            var body = JsonSerializer.Deserialize<BillingInvoiceEnvelope>(payload, BillingInvoiceEnvelope.Json)!.Payload;
            return body.GetProperty("sourceType").GetString() == "PLATFORM_SUBSCRIPTION" && body.GetProperty("toStatus").GetString() == "PAID"
                ? (body.GetProperty("tenantId").GetGuid(), body.GetProperty("invoiceId").GetGuid(), body.GetProperty("sourceId").GetGuid()) : null;
        }
        catch (Exception error)when (error is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
