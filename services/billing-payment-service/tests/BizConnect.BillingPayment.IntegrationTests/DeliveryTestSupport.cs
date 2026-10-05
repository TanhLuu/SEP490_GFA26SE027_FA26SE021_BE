using System.Collections.Concurrent;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.BillingPayment.IntegrationTests;
// Controlled transport proves application/DB semantics ONLY. It is not a live broker.
internal sealed class ControlledEventTransport : IEventTransport
{
    public bool Configured {get;set;}=true;
    public ConcurrentQueue<IntegrationEnvelope> Messages {get;}=new();
    public Func<IntegrationEnvelope,CancellationToken,Task<PublishOutcome>> Operation {get;set;}=(_,_)=>Task.FromResult(PublishOutcome.Acknowledged);
    public Task<bool> ReadyAsync(CancellationToken ct)=>Task.FromResult(Configured);
    public Task<PublishOutcome> PublishAsync(IntegrationEnvelope envelope,CancellationToken ct){Messages.Enqueue(envelope);return Operation(envelope,ct);}
}
internal sealed class DeliveryClock(DateTimeOffset now):TimeProvider
{
    public DateTimeOffset Now {get;set;}=now;
    public override DateTimeOffset GetUtcNow()=>Now;
}
internal static class DeliveryArrange
{
    public static Invoice Invoice(DateTimeOffset now,InvoiceStatus status=InvoiceStatus.ISSUED,decimal paid=0,DateTimeOffset? due=null)=>new()
    {
        InvoiceId=Guid.NewGuid(),TenantId=BillingApi.TenantA,PayerType=PayerType.COMPANY,PayerId=Guid.NewGuid(),PayeeType=PayeeType.TENANT,
        PayeeId=BillingApi.TenantA,SourceType=InvoiceSourceType.MEMBERSHIP_FEE,SourceId=Guid.NewGuid(),InvoiceNumber="D-"+Guid.NewGuid().ToString("N"),
        Currency="VND",Subtotal=500000,TotalAmount=500000,PaidAmount=paid,Status=status,IssuedAt=now.AddDays(-1),DueAt=due??now.AddHours(-1),
        CreatedAt=now.AddDays(-1),UpdatedAt=now,Version=0
    };
    public static OutboxMessage Event(DateTimeOffset now,string? type=null)=>new()
    {
        EventId=Guid.NewGuid(),EventType=type??InvoiceEvents.StatusChanged,AggregateType="Invoice",AggregateId=Guid.NewGuid(),
        PayloadVersion=1,Payload="{\"safe\":true}",OccurredAt=now,Status=OutboxStatus.PENDING
    };
    public static IntegrationEnvelope Incoming(DateTimeOffset now,string payload="{\"safe\":true}")=>new(
        Guid.NewGuid(),"test.billing.safe.v1",1,now,"test-producer","Test",Guid.NewGuid(),JsonSerializer.Deserialize<JsonElement>(payload));
}
internal sealed class LocalInboxHandler(BillingPaymentDbContext db):IIntegrationEventHandler
{
    public string EventType=>"test.billing.safe.v1";public int PayloadVersion=>1;public string ProducerService=>"test-producer";
    public int Calls {get;private set;} public bool Fail {get;set;}
    public Func<CancellationToken,Task>? Barrier {get;set;}
    public async Task HandleAsync(IntegrationEnvelope envelope,CancellationToken ct)
    {
        Calls++;if(Barrier is not null)await Barrier(ct);
        db.OutboxMessages.Add(DeliveryArrange.Event(envelope.OccurredAt,"test.handler.local-mutation.v1"));
        await db.SaveChangesAsync(ct);
        if(Fail)throw new InvalidOperationException("controlled-secret-provider-raw");
    }
}
