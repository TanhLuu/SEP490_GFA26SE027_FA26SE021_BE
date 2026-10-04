using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;

namespace BizConnect.BillingPayment.Application.Delivery;

public sealed record IntegrationEnvelope(Guid EventId, string EventType, int PayloadVersion, DateTimeOffset OccurredAt,
    string ProducerService, string? AggregateType, Guid? AggregateId, JsonElement Payload)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, MaxDepth = 24 };
    public static IntegrationEnvelope From(OutboxMessage row)
    {
        BillingActor.Require(Encoding.UTF8.GetByteCount(row.Payload) <= 65536,400,"INVALID_EVENT_ENVELOPE");
        using var body = JsonDocument.Parse(row.Payload, new JsonDocumentOptions { MaxDepth = 23 });
        var result = new IntegrationEnvelope(row.EventId, row.EventType, row.PayloadVersion, row.OccurredAt,
            "billing-payment-service", row.AggregateType, row.AggregateId, body.RootElement.Clone());
        result.Validate(); return result;
    }
    public void Validate()
    {
        BillingActor.Require(EventId != Guid.Empty && !string.IsNullOrWhiteSpace(EventType) && EventType.Length <= 150 &&
            !EventType.Any(char.IsControl) && !string.IsNullOrWhiteSpace(ProducerService) && ProducerService.Length <= 100 &&
            !ProducerService.Any(char.IsControl) && PayloadVersion > 0 && OccurredAt != default &&
            OccurredAt.Offset == TimeSpan.Zero && (AggregateType is null || AggregateType.Length <= 100 && !AggregateType.Any(char.IsControl)) &&
            AggregateId != Guid.Empty && Payload.ValueKind == JsonValueKind.Object &&
            Encoding.UTF8.GetByteCount(Payload.GetRawText()) <= 65536, 400, "INVALID_EVENT_ENVELOPE");
        try { using var bounded = JsonDocument.Parse(Payload.GetRawText(),new JsonDocumentOptions{MaxDepth=23}); }
        catch (JsonException) { throw new BillingException(400,"INVALID_EVENT_ENVELOPE"); }
    }
}
public enum PublishOutcome { Acknowledged, Unavailable, Rejected }
public interface IEventTransport
{
    bool Configured { get; }
    Task<bool> ReadyAsync(CancellationToken ct);
    Task<PublishOutcome> PublishAsync(IntegrationEnvelope envelope, CancellationToken ct);
}
// Only an approved adapter may return Acknowledged after its native broker confirmation.
// The transport must honor cancellation. Local write success alone does not constitute acknowledgement.
public interface IOutboxStore
{
    Task<bool> ProcessNextAsync(DateTimeOffset now, Func<OutboxMessage, CancellationToken, Task> operation, CancellationToken ct);
}
public sealed record RetrySettings(int MaxAttempts = 8, int BaseSeconds = 2, int MaxSeconds = 300)
{
    public void Validate() => BillingActor.Require(MaxAttempts is >= 1 and <= 30 && BaseSeconds is >= 1 and <= 60 &&
        MaxSeconds >= BaseSeconds && MaxSeconds <= 3600, 400, "INVALID_RETRY_CONFIGURATION");
    public DateTimeOffset Next(DateTimeOffset now, int count)
    { Validate(); return now.AddSeconds(Math.Min(MaxSeconds, BaseSeconds * Math.Pow(2, Math.Clamp(count - 1, 0, 20)))); }
}
public static class DeliveryRules
{
    public const string ReminderDue = "billing.payment_reminder.due.v1";
    public static bool SupportedOutbox(string type, int version) => version == 1 && type is
        "billing.membership_fee.invoice_issued.v1" or "billing.invoice.status_changed.v1" or "billing.refund.status_changed.v1" or ReminderDue;
    public static string Failure(string code, DateTimeOffset? next) => JsonSerializer.Serialize(new { code, nextAttemptAt = next }, IntegrationEnvelope.Json);
    public static DateTimeOffset? NextAttempt(string? metadata)
    {
        try { using var json = JsonDocument.Parse(metadata ?? "{}");
            return json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("nextAttemptAt", out var p) && p.ValueKind == JsonValueKind.String && p.TryGetDateTimeOffset(out var at) ? at : null; }
        catch (JsonException) { return null; }
    }
    public static bool Outstanding(Invoice invoice) => (invoice.Status is InvoiceStatus.ISSUED or InvoiceStatus.OVERDUE or InvoiceStatus.PARTIALLY_PAID) &&
        invoice.TotalAmount - invoice.PaidAmount > 0;
    public static bool ReminderEligible(Invoice invoice, PaymentReminder reminder, DateTimeOffset now) =>
        reminder.Status == ReminderStatus.SCHEDULED && reminder.ScheduledAt <= now && Outstanding(invoice);
    public static Guid Id(string text) => new(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0, 16));
    public static Guid OverdueId(Invoice invoice) => Id($"overdue:{invoice.InvoiceId:D}:{invoice.DueAt!.Value.ToUnixTimeMilliseconds()}");
    public static Guid ScheduledBatchId(DateTimeOffset start,DateTimeOffset end) => Id($"momo-scheduled:{start:O}:{end:O}");
    public static ReconciliationWindow Window(DateTimeOffset now, int intervalSeconds, int lookbackSeconds)
    {
        BillingActor.Require(intervalSeconds is >= 60 and <= 86400 && lookbackSeconds >= intervalSeconds &&
            lookbackSeconds <= 31 * 86400, 400, "INVALID_RECONCILIATION_SCHEDULE");
        var end = DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds() / intervalSeconds * intervalSeconds);
        var start = end.AddSeconds(-lookbackSeconds);
        return new(ScheduledBatchId(start,end), start, end);
    }
}
public sealed record ReconciliationWindow(Guid BatchId, DateTimeOffset Start, DateTimeOffset End);
public interface IScheduledReconciliation { Task RunScheduledAsync(ReconciliationWindow window, CancellationToken ct); }
public enum InboxOutcome { Processed, Duplicate, Retry, Rejected, Conflict }
public interface IIntegrationEventHandler
{
    string EventType { get; } int PayloadVersion { get; } string ProducerService { get; }
    Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct);
}
public interface IInboxProcessor
{
    // Verified producer comes from an authenticated transport boundary, never the untrusted body.
    Task<InboxOutcome> DispatchVerifiedAsync(string verifiedProducer, IntegrationEnvelope envelope, CancellationToken ct);
}
public interface IReminderProcessor { Task<int> RunAsync(int batchSize, CancellationToken ct); }
public interface IReconciliationScheduler { Task<bool> RunAsync(int intervalSeconds, int lookbackSeconds, CancellationToken ct); }
public interface IEventRecovery
{
    Task RetryOutboxAsync(Guid id, CancellationToken ct);
    Task RetryInboxAsync(Guid id, CancellationToken ct);
}
