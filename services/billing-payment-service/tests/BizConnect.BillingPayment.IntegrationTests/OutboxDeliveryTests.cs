using System.Net;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class OutboxDeliveryTests(PostgreSqlFixture fixture)
{
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Publisher_AcknowledgementPreservesCompanyPaidV1AndSkipsPublishedRows()
    {
        await using var database=await fixture.CreateDatabaseAsync();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        var invoice=DeliveryArrange.Invoice(clock.Now,InvoiceStatus.PAID,500000);
        var history=new InvoiceStatusHistory{InvoiceStatusHistoryId=Guid.NewGuid(),InvoiceId=invoice.InvoiceId,FromStatus=InvoiceStatus.ISSUED,
            ToStatus=InvoiceStatus.PAID,ChangedAt=clock.Now,ChangedByType=ActorType.SYSTEM};
        var row=InvoiceEvents.Changed(invoice,history);
        await using var db=database.OpenContext();db.OutboxMessages.Add(row);await db.SaveChangesAsync();
        var transport=new ControlledEventTransport();var publisher=new OutboxPublisher(new OutboxStore(db),transport,clock);
        Assert.Equal(1,await publisher.RunAsync(20,new(),5,default));Assert.Equal(0,await publisher.RunAsync(20,new(),5,default));
        var envelope=Assert.Single(transport.Messages);Assert.Equal(row.EventId,envelope.EventId);
        Assert.Equal("billing.invoice.status_changed.v1",envelope.EventType);Assert.Equal(1,envelope.PayloadVersion);
        var payload=envelope.Payload;Assert.Equal(11,payload.EnumerateObject().Count());
        Assert.Equal("PAID",payload.GetProperty("toStatus").GetString());Assert.Equal(invoice.SourceId,payload.GetProperty("sourceId").GetGuid());
        Assert.Equal("MEMBERSHIP_FEE",payload.GetProperty("sourceType").GetString());
        Assert.Equal("COMPANY",payload.GetProperty("payerType").GetString());Assert.Equal("TENANT",payload.GetProperty("payeeType").GetString());
        Assert.Equal(OutboxStatus.PUBLISHED,(await db.OutboxMessages.SingleAsync()).Status);Assert.NotNull((await db.OutboxMessages.SingleAsync()).PublishedAt);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Publisher_OutageBackoffExhaustionAndAdminRecoveryKeepOriginalIdentity()
    {
        await using var database=await fixture.CreateDatabaseAsync();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        await using var db=database.OpenContext();var row=DeliveryArrange.Event(clock.Now);db.Add(row);await db.SaveChangesAsync();
        var transport=new ControlledEventTransport{Operation=(_,_)=>throw new InvalidOperationException("broker-password-private-token")};
        var publisher=new OutboxPublisher(new OutboxStore(db),transport,clock);
        Assert.Equal(1,await publisher.RunAsync(20,new(2,2,30),5,default));Assert.Equal(0,await publisher.RunAsync(20,new(2,2,30),5,default));
        var failed=await db.OutboxMessages.SingleAsync();Assert.Equal(1,failed.RetryCount);Assert.Null(failed.PublishedAt);
        Assert.DoesNotContain("password",failed.LastError!);Assert.Contains("BROKER_UNAVAILABLE",failed.LastError!);
        clock.Now=clock.Now.AddSeconds(3);Assert.Equal(1,await publisher.RunAsync(20,new(2,2,30),5,default));
        Assert.Equal(OutboxStatus.FAILED,(await db.OutboxMessages.SingleAsync()).Status);
        await using var api=new BillingApi(database);using var sa=api.Client("sa");
        Assert.Equal(HttpStatusCode.NoContent,(await sa.PostAsync("/api/billing/operations/outbox/"+row.EventId+"/retry",null)).StatusCode);
        transport.Operation=(_,_)=>Task.FromResult(PublishOutcome.Acknowledged);
        Assert.Equal(1,await publisher.RunAsync(20,new(),5,default));Assert.All(transport.Messages,e=>Assert.Equal(row.EventId,e.EventId));
        Assert.Equal(OutboxStatus.PUBLISHED,(await db.OutboxMessages.SingleAsync()).Status);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Publisher_MultipleContextsClaimOnceWhileAcknowledgementIsPending()
    {
        await using var database=await fixture.CreateDatabaseAsync();var now=DateTimeOffset.UtcNow;
        await using var a=database.OpenContext();await using var b=database.OpenContext();var row=DeliveryArrange.Event(now);a.Add(row);await a.SaveChangesAsync();
        var started=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport=new ControlledEventTransport{Operation=async(_,ct)=>{started.TrySetResult();await release.Task.WaitAsync(ct);return PublishOutcome.Acknowledged;}};
        var first=new OutboxPublisher(new OutboxStore(a),transport,TimeProvider.System).RunAsync(1,new(),10,default);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            Assert.Equal(0,await new OutboxPublisher(new OutboxStore(b),transport,TimeProvider.System).RunAsync(1,new(),5,default));
            Assert.Equal(OutboxStatus.PENDING,(await b.OutboxMessages.AsNoTracking().SingleAsync()).Status);
        }finally{release.TrySetResult();}
        Assert.Equal(1,await first);Assert.Single(transport.Messages);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Publisher_CrashAfterAcknowledgementReplaysSameUuidWithoutExactlyOnceClaim()
    {
        await using var database=await fixture.CreateDatabaseAsync();var row=DeliveryArrange.Event(DateTimeOffset.UtcNow);
        await using(var seed=database.OpenContext()){seed.Add(row);await seed.SaveChangesAsync();}
        var transport=new ControlledEventTransport();
        await using(var crashing=new BillingPaymentDbContext(new DbContextOptionsBuilder<BillingPaymentDbContext>()
            .UseNpgsql(database.ConnectionString).AddInterceptors(new FailCommit()).Options))
            await Assert.ThrowsAsync<InvalidOperationException>(()=>new OutboxPublisher(new OutboxStore(crashing),transport,TimeProvider.System).RunAsync(1,new(),5,default));
        await using var recovery=database.OpenContext();Assert.Equal(OutboxStatus.PENDING,(await recovery.OutboxMessages.SingleAsync()).Status);
        Assert.Equal(1,await new OutboxPublisher(new OutboxStore(recovery),transport,TimeProvider.System).RunAsync(1,new(),5,default));
        Assert.Equal(2,transport.Messages.Count);Assert.All(transport.Messages,e=>Assert.Equal(row.EventId,e.EventId));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Publisher_PoisonAndDeferredRowsDoNotStarveLaterValidRows()
    {
        await using var database=await fixture.CreateDatabaseAsync();var now=DateTimeOffset.UtcNow;
        await using var db=database.OpenContext();var deferred=DeliveryArrange.Event(now.AddHours(-3));
        deferred.LastError=DeliveryRules.Failure("BROKER_UNAVAILABLE",now.AddHours(1));
        var poison=DeliveryArrange.Event(now.AddHours(-2),"unsupported");var later=DeliveryArrange.Event(now.AddHours(-1));later.LastError="legacy text";
        db.AddRange(deferred,poison,later);await db.SaveChangesAsync();var transport=new ControlledEventTransport();
        Assert.Equal(2,await new OutboxPublisher(new OutboxStore(db),transport,TimeProvider.System).RunAsync(3,new(),5,default));
        Assert.Equal(later.EventId,Assert.Single(transport.Messages).EventId);
        var rows=await db.OutboxMessages.ToDictionaryAsync(x=>x.EventId);
        Assert.Equal(OutboxStatus.PENDING,rows[deferred.EventId].Status);Assert.Equal(OutboxStatus.FAILED,rows[poison.EventId].Status);
        Assert.Contains("INVALID_OUTBOX_CONTRACT",rows[poison.EventId].LastError!);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Publisher_UnconfiguredTimeoutAndCancellationFailSafely()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var db=database.OpenContext();
        var row=DeliveryArrange.Event(DateTimeOffset.UtcNow);db.Add(row);await db.SaveChangesAsync();
        var noBroker=new OutboxPublisher(new OutboxStore(db),new UnconfiguredEventTransport(),TimeProvider.System);
        Assert.Equal("BROKER_TRANSPORT_NOT_CONFIGURED",(await Assert.ThrowsAsync<BillingException>(()=>noBroker.RunAsync(1,new(),1,default))).Code);
        Assert.Equal(0,(await db.OutboxMessages.SingleAsync()).RetryCount);
        var transport=new ControlledEventTransport{Operation=async(_,ct)=>{await Task.Delay(Timeout.InfiniteTimeSpan,ct);return PublishOutcome.Acknowledged;}};
        var publisher=new OutboxPublisher(new OutboxStore(db),transport,TimeProvider.System);
        Assert.Equal(1,await publisher.RunAsync(1,new(),1,default));Assert.Contains("BROKER_TIMEOUT",(await db.OutboxMessages.SingleAsync()).LastError!);
        await database.ExecuteAsync("UPDATE \"OutboxMessage\" SET last_error=NULL");
        using var cancel=new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>publisher.RunAsync(1,new(),5,cancel.Token));
        db.ChangeTracker.Clear();Assert.Equal(1,(await db.OutboxMessages.SingleAsync()).RetryCount);
        transport.Operation=(_,_)=>Task.FromResult(PublishOutcome.Rejected);
        Assert.Equal(1,await publisher.RunAsync(1,new(1),5,default));
        var rejected=await db.OutboxMessages.SingleAsync();Assert.Equal(OutboxStatus.FAILED,rejected.Status);Assert.Null(rejected.PublishedAt);Assert.Contains("BROKER_REJECTED",rejected.LastError!);
    }
    private sealed class FailCommit:SaveChangesInterceptor
    {
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data,int result,CancellationToken ct=default)=>
            throw new InvalidOperationException("controlled crash after transport acknowledgement");
    }
}
