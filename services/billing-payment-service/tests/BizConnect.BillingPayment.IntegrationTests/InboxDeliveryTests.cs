using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using Microsoft.EntityFrameworkCore;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class InboxDeliveryTests(PostgreSqlFixture fixture)
{
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_ProcessesAtomicallyAndDeduplicatesReorderedJsonWithoutSecondMutation()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var db=database.OpenContext();
        var clock=new DeliveryClock(DateTimeOffset.UtcNow);var message=DeliveryArrange.Incoming(clock.Now,"{\"a\":1,\"b\":2}");
        var handler=new LocalInboxHandler(db);var processor=new InboxProcessor(db,[handler],clock);
        Assert.Equal(InboxOutcome.Processed,await processor.DispatchVerifiedAsync("test-producer",message,default));
        var reordered=message with{Payload=System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>("{\"b\":2,\"a\":1}")};
        Assert.Equal(InboxOutcome.Duplicate,await processor.DispatchVerifiedAsync("test-producer",reordered,default));
        Assert.Equal(1,handler.Calls);Assert.Single(await db.OutboxMessages.ToArrayAsync());
        var row=await db.InboxMessages.SingleAsync();Assert.Equal(InboxStatus.PROCESSED,row.Status);Assert.NotNull(row.ProcessedAt);
        Assert.Equal(InboxOutcome.Conflict,await processor.DispatchVerifiedAsync("test-producer",message with{AggregateId=Guid.NewGuid()},default));
        Assert.Equal(InboxOutcome.Conflict,await processor.DispatchVerifiedAsync("test-producer",message with{Payload=System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>("{\"a\":9}")},default));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_UnexpectedProducerVersionTypeAndMalformedEnvelopeNeverExecuteHandler()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var db=database.OpenContext();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        var handler=new LocalInboxHandler(db);var processor=new InboxProcessor(db,[handler],clock);var valid=DeliveryArrange.Incoming(clock.Now);
        Assert.Equal(InboxOutcome.Rejected,await processor.DispatchVerifiedAsync("forged-producer",valid,default));
        Assert.Empty(await db.InboxMessages.ToArrayAsync());
        foreach(var bad in new[]{valid with{EventId=Guid.NewGuid(),PayloadVersion=2},valid with{EventId=Guid.NewGuid(),EventType="unknown"},
            valid with{EventId=Guid.NewGuid(),ProducerService="unexpected"}})
        {
            Assert.Equal(InboxOutcome.Rejected,await processor.DispatchVerifiedAsync(bad.ProducerService,bad,default));
            Assert.Equal(InboxOutcome.Rejected,await processor.DispatchVerifiedAsync(bad.ProducerService,bad,default));
        }
        await Assert.ThrowsAsync<BillingException>(()=>processor.DispatchVerifiedAsync("test-producer",valid with{EventId=Guid.Empty},default));
        Assert.Equal(0,handler.Calls);Assert.Empty(await db.OutboxMessages.ToArrayAsync());
        Assert.All(await db.InboxMessages.ToArrayAsync(),row=>{Assert.Equal(InboxStatus.FAILED,row.Status);Assert.Equal("{}",row.Payload);});
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_HandlerFailureRollsBackBusinessMutationAndRetriesSameMessageSafely()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var db=database.OpenContext();
        var clock=new DeliveryClock(DateTimeOffset.UtcNow);var message=DeliveryArrange.Incoming(clock.Now);
        var handler=new LocalInboxHandler(db){Fail=true};var processor=new InboxProcessor(db,[handler],clock);
        Assert.Equal(InboxOutcome.Retry,await processor.DispatchVerifiedAsync("test-producer",message,default));
        Assert.Empty(await db.OutboxMessages.ToArrayAsync());var failed=await db.InboxMessages.SingleAsync();
        Assert.Equal(InboxStatus.FAILED,failed.Status);Assert.Equal(1,failed.RetryCount);Assert.Null(failed.ProcessedAt);
        Assert.DoesNotContain("controlled-secret",failed.LastError!);Assert.Contains("INBOX_HANDLER_FAILED",failed.LastError!);
        Assert.Equal(InboxOutcome.Retry,await processor.DispatchVerifiedAsync("test-producer",message,default));Assert.Equal(1,handler.Calls);
        handler.Fail=false;clock.Now=clock.Now.AddSeconds(3);
        Assert.Equal(InboxOutcome.Processed,await processor.DispatchVerifiedAsync("test-producer",message,default));
        Assert.Single(await db.OutboxMessages.ToArrayAsync());Assert.Equal(2,handler.Calls);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_TwoContextsDeliverDuplicateOnlyOnceAndCancellationRollsBack()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var a=database.OpenContext();await using var b=database.OpenContext();
        var message=DeliveryArrange.Incoming(DateTimeOffset.UtcNow);
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstHandler=new LocalInboxHandler(a){Barrier=async ct=>{entered.TrySetResult();await release.Task.WaitAsync(ct);}};
        var secondHandler=new LocalInboxHandler(b);
        var first=new InboxProcessor(a,[firstHandler],TimeProvider.System).DispatchVerifiedAsync("test-producer",message,default);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second=new InboxProcessor(b,[secondHandler],TimeProvider.System).DispatchVerifiedAsync("test-producer",message,default);
        release.TrySetResult();Assert.Equal(InboxOutcome.Processed,await first);Assert.Equal(InboxOutcome.Duplicate,await second);
        Assert.Equal(1,firstHandler.Calls+secondHandler.Calls);Assert.Single(await b.OutboxMessages.ToArrayAsync());
        var cancelled=DeliveryArrange.Incoming(DateTimeOffset.UtcNow);
        var blocking=new LocalInboxHandler(a){Barrier=ct=>Task.Delay(Timeout.InfiniteTimeSpan,ct)};
        using var cancel=new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>new InboxProcessor(a,[blocking],TimeProvider.System).DispatchVerifiedAsync("test-producer",cancelled,cancel.Token));
        b.ChangeTracker.Clear();Assert.Single(await b.InboxMessages.ToArrayAsync());Assert.Single(await b.OutboxMessages.ToArrayAsync());
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_RetryLimitAndControlledRecoveryRetainEventAndRejectMissingHandler()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var db=database.OpenContext();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        var handler=new LocalInboxHandler(db){Fail=true};var processor=new InboxProcessor(db,[handler],clock);var message=DeliveryArrange.Incoming(clock.Now);
        for(var i=0;i<8;i++){var outcome=await processor.DispatchVerifiedAsync("test-producer",message,default);Assert.Equal(i==7?InboxOutcome.Rejected:InboxOutcome.Retry,outcome);clock.Now=clock.Now.AddHours(1);}
        Assert.Equal(InboxOutcome.Rejected,await processor.DispatchVerifiedAsync("test-producer",message,default));Assert.Equal(8,handler.Calls);
        var actor=new BillingActor();actor.SetVerifiedIdentity(new(Guid.NewGuid(),"SUPER_ADMIN","SYSTEM","PLATFORM",null));
        await Assert.ThrowsAsync<BillingException>(()=>new EventRecovery(db,actor,[]).RetryInboxAsync(message.EventId,default));
        await new EventRecovery(db,actor,[handler]).RetryInboxAsync(message.EventId,default);
        var reset=await db.InboxMessages.SingleAsync();Assert.Equal(message.EventId,reset.EventId);Assert.Equal(0,reset.RetryCount);
        handler.Fail=false;Assert.Equal(InboxOutcome.Processed,await processor.DispatchVerifiedAsync("test-producer",message,default));
        Assert.Single(await db.OutboxMessages.ToArrayAsync());
    }
}
