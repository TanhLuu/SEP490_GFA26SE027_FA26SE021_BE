using System.Text.Json;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Application.Invoices;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("RabbitMQ")]
[Trait("Category","RealBroker")]
public sealed class RabbitMqDeliveryTests(PostgreSqlFixture postgres,RabbitMqFixture broker)
{
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task PaidOutbox_RealConfirmPreservesCompanyV1EnvelopeAndPersistentProperties()
    {
        await using var database=await postgres.CreateDatabaseAsync();await using var db=database.OpenContext();
        var now=DateTimeOffset.UtcNow;var invoice=DeliveryArrange.Invoice(now,InvoiceStatus.PAID,500000);
        var history=new BizConnect.BillingPayment.Domain.Entities.InvoiceStatusHistory{InvoiceStatusHistoryId=Guid.NewGuid(),InvoiceId=invoice.InvoiceId,
            FromStatus=InvoiceStatus.ISSUED,ToStatus=InvoiceStatus.PAID,ChangedAt=now,ChangedByType=ActorType.SYSTEM};
        var row=InvoiceEvents.Changed(invoice,history);db.Add(row);await db.SaveChangesAsync();
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();
        await using var queue=await QueueLease.Open(channel,row.EventType);
        await using var connection=new RabbitMqConnection(broker.Options(),new DeliveryEnvironment());
        await using var transport=new RabbitMqEventTransport(connection,broker.Options());
        Assert.Equal(1,await new OutboxPublisher(new OutboxStore(db),transport,TimeProvider.System).RunAsync(20,new(),10,default));
        var received=await Get(channel,queue.Name);var envelope=Decode(received);
        Assert.Equal(row.EventId,envelope.EventId);Assert.Equal(row.EventId.ToString("D"),received.BasicProperties.MessageId);
        Assert.Equal(row.EventType,received.RoutingKey);Assert.Equal(row.EventType,received.BasicProperties.Type);
        Assert.Equal("application/json",received.BasicProperties.ContentType);Assert.Equal("utf-8",received.BasicProperties.ContentEncoding);
        Assert.True(received.BasicProperties.Persistent);Assert.Equal("billing-test-publisher",received.BasicProperties.UserId);
        Assert.Equal("billing-payment-service",envelope.ProducerService);Assert.Equal(1,envelope.PayloadVersion);
        Assert.Equal(11,envelope.Payload.EnumerateObject().Count());Assert.Equal("PAID",envelope.Payload.GetProperty("toStatus").GetString());
        Assert.Equal(invoice.SourceId,envelope.Payload.GetProperty("sourceId").GetGuid());Assert.Equal("MEMBERSHIP_FEE",envelope.Payload.GetProperty("sourceType").GetString());
        Assert.Equal(OutboxStatus.PUBLISHED,(await db.OutboxMessages.SingleAsync()).Status);
        Assert.NotNull((await db.OutboxMessages.SingleAsync()).PublishedAt);
        Assert.Equal(0,await new OutboxPublisher(new OutboxStore(db),transport,TimeProvider.System).RunAsync(1,new(),10,default));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task UnroutableMandatory_RealReturnDoesNotMarkPublishedAndRetainsRetryIdentity()
    {
        await using var database=await postgres.CreateDatabaseAsync();await using var db=database.OpenContext();
        var row=DeliveryArrange.Event(DateTimeOffset.UtcNow,"billing.refund.status_changed.v1");db.Add(row);await db.SaveChangesAsync();
        await using var connection=new RabbitMqConnection(broker.Options(),new DeliveryEnvironment());
        await using var transport=new RabbitMqEventTransport(connection,broker.Options());
        Assert.Equal(1,await new OutboxPublisher(new OutboxStore(db),transport,TimeProvider.System).RunAsync(1,new(),10,default));
        var stored=await db.OutboxMessages.SingleAsync();Assert.Equal(row.EventId,stored.EventId);Assert.Equal(OutboxStatus.PENDING,stored.Status);
        Assert.Equal(1,stored.RetryCount);Assert.Null(stored.PublishedAt);Assert.Contains("BROKER_REJECTED",stored.LastError!);
        Assert.DoesNotContain(broker.Options().Password,stored.LastError!);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task BrokerOutage_RetrySameUuidAndReadinessRecoverAfterRealNodeRestart()
    {
        await using var database=await postgres.CreateDatabaseAsync();await using var db=database.OpenContext();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        var row=DeliveryArrange.Event(clock.Now);db.Add(row);await db.SaveChangesAsync();
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();
        await using var queue=await QueueLease.Open(channel,row.EventType);
        await using var connection=new RabbitMqConnection(broker.Options(),new DeliveryEnvironment());
        await using var transport=new RabbitMqEventTransport(connection,broker.Options());
        await using var services=Services(database);var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["RabbitMQ:Enabled"]="true"}).Build();
        var health=new DeliveryReadiness(services.GetRequiredService<IServiceScopeFactory>(),transport,config);
        Assert.Equal(HealthStatus.Healthy,(await health.CheckHealthAsync(new())).Status);
        await broker.StopBrokerAsync();
        try
        {
            Assert.Equal(HealthStatus.Unhealthy,(await health.CheckHealthAsync(new())).Status);
            Assert.Equal(1,await new OutboxPublisher(new OutboxStore(db),transport,clock).RunAsync(1,new(),5,default));
            var stored=await db.OutboxMessages.SingleAsync();Assert.Equal(OutboxStatus.PENDING,stored.Status);Assert.Null(stored.PublishedAt);
            Assert.Equal(row.EventId,stored.EventId);Assert.DoesNotContain(broker.Options().Password,stored.LastError!);
        }
        finally{await broker.StartBrokerAsync();}
        await Until(async()=>await transport.ReadyAsync(default));clock.Now=clock.Now.AddSeconds(10);
        Assert.Equal(HealthStatus.Healthy,(await health.CheckHealthAsync(new())).Status);
        Assert.Equal(1,await new OutboxPublisher(new OutboxStore(db),transport,clock).RunAsync(1,new(),10,default));
        await using var recovered=await broker.ConnectAsync();await using var recoveredChannel=await recovered.CreateChannelAsync();
        Assert.Equal(row.EventId,Decode(await Get(recoveredChannel,queue.Name)).EventId);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task ConcurrentPublishers_PostgreSqlSkipLockedDistributesRealBrokerMessagesWithoutLoss()
    {
        await using var database=await postgres.CreateDatabaseAsync();var rows=Enumerable.Range(0,12).Select(_=>DeliveryArrange.Event(DateTimeOffset.UtcNow)).ToArray();
        await using(var db=database.OpenContext()){db.AddRange(rows);await db.SaveChangesAsync();}
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();
        await using var queue=await QueueLease.Open(channel,rows[0].EventType);
        await using var firstConnection=new RabbitMqConnection(broker.Options(),new DeliveryEnvironment());
        await using var secondConnection=new RabbitMqConnection(broker.Options(),new DeliveryEnvironment());
        await using var firstTransport=new RabbitMqEventTransport(firstConnection,broker.Options());
        await using var secondTransport=new RabbitMqEventTransport(secondConnection,broker.Options());
        await using var first=database.OpenContext();await using var second=database.OpenContext();
        var counts=await Task.WhenAll(new OutboxPublisher(new OutboxStore(first),firstTransport,TimeProvider.System).RunAsync(20,new(),10,default),
            new OutboxPublisher(new OutboxStore(second),secondTransport,TimeProvider.System).RunAsync(20,new(),10,default));
        Assert.Equal(12,counts.Sum());var ids=new List<Guid>();for(var i=0;i<12;i++)ids.Add(Decode(await Get(channel,queue.Name)).EventId);
        Assert.Equal(rows.Select(x=>x.EventId).Order(),ids.Order());Assert.Equal(12,ids.Distinct().Count());
        Assert.Null(await channel.BasicGetAsync(queue.Name,true));Assert.Equal(12,await first.OutboxMessages.CountAsync(x=>x.Status==OutboxStatus.PUBLISHED));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task CrashAfterRealConfirm_PostgreSqlRollbackReplaysSameEventIdAtLeastOnce()
    {
        await using var database=await postgres.CreateDatabaseAsync();var row=DeliveryArrange.Event(DateTimeOffset.UtcNow);
        await using(var seed=database.OpenContext()){seed.Add(row);await seed.SaveChangesAsync();}
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();
        await using var queue=await QueueLease.Open(channel,row.EventType);
        await using var connection=new RabbitMqConnection(broker.Options(),new DeliveryEnvironment());await using var transport=new RabbitMqEventTransport(connection,broker.Options());
        await using(var crash=new BillingPaymentDbContext(new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(database.ConnectionString)
            .AddInterceptors(new Crash()).Options))await Assert.ThrowsAsync<InvalidOperationException>(()=>new OutboxPublisher(new OutboxStore(crash),transport,TimeProvider.System).RunAsync(1,new(),10,default));
        Assert.Equal(row.EventId,Decode(await Get(channel,queue.Name)).EventId);
        await using var recover=database.OpenContext();Assert.Equal(OutboxStatus.PENDING,(await recover.OutboxMessages.SingleAsync()).Status);
        Assert.Equal(1,await new OutboxPublisher(new OutboxStore(recover),transport,TimeProvider.System).RunAsync(1,new(),10,default));
        Assert.Equal(row.EventId,Decode(await Get(channel,queue.Name)).EventId);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Reminder_EligibleDueInvoiceReachesRealBrokerWithoutNotificationOrFinancialMutation()
    {
        await using var database=await postgres.CreateDatabaseAsync();await using var db=database.OpenContext();var now=DateTimeOffset.UtcNow;
        var invoice=DeliveryArrange.Invoice(now);db.Add(invoice);await db.SaveChangesAsync();
        Assert.Equal(1,await new ReminderProcessor(db,TimeProvider.System).RunAsync(20,default));
        var row=await db.OutboxMessages.SingleAsync();Assert.Equal(DeliveryRules.ReminderDue,row.EventType);
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();
        await using var queue=await QueueLease.Open(channel,row.EventType);
        await using var connection=new RabbitMqConnection(broker.Options(),new DeliveryEnvironment());await using var transport=new RabbitMqEventTransport(connection,broker.Options());
        Assert.Equal(1,await new OutboxPublisher(new OutboxStore(db),transport,TimeProvider.System).RunAsync(20,new(),10,default));
        var received=Decode(await Get(channel,queue.Name));Assert.Equal(row.EventId,received.EventId);Assert.Equal(DeliveryRules.ReminderDue,received.EventType);
        Assert.Equal(1,received.PayloadVersion);Assert.Equal("billing-payment-service",received.ProducerService);
        Assert.Equal(InvoiceStatus.ISSUED,(await db.Invoices.SingleAsync()).Status);Assert.Equal(0,(await db.Invoices.SingleAsync()).PaidAmount);
        Assert.Equal(ReminderStatus.TRIGGERED,(await db.PaymentReminders.SingleAsync()).Status);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_ManualAckWaitsForCommitAndDuplicateRealDeliveriesMutateOnlyOnce()
    {
        await using var database=await postgres.CreateDatabaseAsync();var state=new HandlerState();
        state.Barrier=async ct=>{state.Started.TrySetResult();await state.Release.Task.WaitAsync(ct);};
        await using var services=Services(database,state);var options=InboxOptions();
        var adapter=Adapter(services,options);await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();
        await adapter.StartAsync(channel,default);await using var cleanup=new QueueLease(channel,options.InboxQueue,options.InboxDeadLetterQueue);
        var envelope=DeliveryArrange.Incoming(DateTimeOffset.UtcNow);await Publish(native,envelope,options.UserName);
        await state.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try{Assert.Equal(1,await broker.UnackedAsync(options.InboxQueue));Assert.Equal(0L,await database.ScalarAsync<long>("SELECT count(*) FROM \"InboxMessage\""));}
        finally{state.Release.TrySetResult();}
        await Until(async()=>await database.ScalarAsync<long>("SELECT count(*) FROM \"InboxMessage\" WHERE status='PROCESSED'")==1);
        await Publish(native,envelope,options.UserName);await Until(async()=>await broker.UnackedAsync(options.InboxQueue)==0);
        await Task.Delay(200);Assert.Equal(1L,await database.ScalarAsync<long>("SELECT count(*) FROM \"OutboxMessage\""));
        Assert.Equal(1L,await database.ScalarAsync<long>("SELECT count(*) FROM \"InboxMessage\""));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_PoisonWrongProducerTypeVersionAndMalformedEnvelopeDeadLetterWithoutMutation()
    {
        await using var database=await postgres.CreateDatabaseAsync();await using var services=Services(database);var options=InboxOptions();
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();await Adapter(services,options).StartAsync(channel,default);
        await using var cleanup=new QueueLease(channel,options.InboxQueue,options.InboxDeadLetterQueue);
        var original=DeliveryArrange.Incoming(DateTimeOffset.UtcNow);
        var cases=new[]{original with{ProducerService="attacker"},original with{PayloadVersion=99},original with{EventId=Guid.Empty},original with{EventType="test.unsupported.v1"}};
        foreach(var envelope in cases)
        {
            // Keep the valid bound routing key so producer/version failures are exercised independently of routing mismatch.
            await using var publish=await native.CreateChannelAsync(new CreateChannelOptions(true,true));
            await publish.BasicPublishAsync(RabbitMqOptions.EventExchange,original.EventType,true,RabbitMqEventTransport.Properties(envelope,options.UserName),JsonSerializer.SerializeToUtf8Bytes(envelope,IntegrationEnvelope.Json));
        }
        await using(var publish=await native.CreateChannelAsync(new CreateChannelOptions(true,true)))
            await publish.BasicPublishAsync(RabbitMqOptions.EventExchange,original.EventType,true,RabbitMqEventTransport.Properties(original,options.UserName),"{malformed"u8.ToArray());
        for(var i=0;i<5;i++){var message=await Get(channel,options.InboxDeadLetterQueue);Assert.NotNull(message.BasicProperties.Headers);}
        Assert.Equal(0L,await database.ScalarAsync<long>("SELECT count(*) FROM \"InboxMessage\""));Assert.Equal(0L,await database.ScalarAsync<long>("SELECT count(*) FROM \"OutboxMessage\""));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_DurableFailureAckTransfersToBoundedApplicationRetryAndRecoversAfterAdapterRestart()
    {
        await using var database=await postgres.CreateDatabaseAsync();var state=new HandlerState{Fail=true};var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        await using var services=Services(database,state,clock:clock);var options=InboxOptions();var adapter=Adapter(services,options,clock);
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();await adapter.StartAsync(channel,default);
        await using var cleanup=new QueueLease(channel,options.InboxQueue,options.InboxDeadLetterQueue);
        var envelope=DeliveryArrange.Incoming(clock.Now);await Publish(native,envelope,options.UserName);
        await Until(async()=>await database.ScalarAsync<long>("SELECT count(*) FROM \"InboxMessage\" WHERE status='FAILED'")==1);
        await Until(async()=>await broker.UnackedAsync(options.InboxQueue)==0);
        Assert.Equal(0L,await database.ScalarAsync<long>("SELECT count(*) FROM \"OutboxMessage\""));Assert.Equal(0,await adapter.RetryDueAsync(default));
        Assert.DoesNotContain("controlled-secret",await database.ScalarAsync<string>("SELECT last_error FROM \"InboxMessage\""));
        state.Fail=false;clock.Now=clock.Now.AddSeconds(5);
        var restarted=Adapter(services,options,clock);Assert.Equal(1,await restarted.RetryDueAsync(default));Assert.Equal(0,await restarted.RetryDueAsync(default));
        Assert.Equal(1L,await database.ScalarAsync<long>("SELECT count(*) FROM \"OutboxMessage\""));
        Assert.Equal(1L,await database.ScalarAsync<long>("SELECT count(*) FROM \"InboxMessage\" WHERE status='PROCESSED'"));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Inbox_BeforeDurableIntakeFailureHasOneDelayedRedeliveryThenInspectableDlq()
    {
        await using var database=await postgres.CreateDatabaseAsync();await using var services=Services(database,intakeFails:true);var options=InboxOptions();
        await using var native=await broker.ConnectAsync();await using var channel=await native.CreateChannelAsync();await Adapter(services,options).StartAsync(channel,default);
        await using var cleanup=new QueueLease(channel,options.InboxQueue,options.InboxDeadLetterQueue);
        var envelope=DeliveryArrange.Incoming(DateTimeOffset.UtcNow);await Publish(native,envelope,options.UserName);
        Assert.Equal(envelope.EventId,Decode(await Get(channel,options.InboxDeadLetterQueue)).EventId);
        Assert.Equal(0L,await database.ScalarAsync<long>("SELECT count(*) FROM \"InboxMessage\""));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task ValidatedUserId_NativeBrokerRejectsForgedAuthenticatedPublisherIdentity()
    {
        await using var native=await broker.ConnectAsync();await using var consumer=await native.CreateChannelAsync();
        var envelope=DeliveryArrange.Incoming(DateTimeOffset.UtcNow);await using var queue=await QueueLease.Open(consumer,envelope.EventType);
        await using var publish=await native.CreateChannelAsync(new CreateChannelOptions(true,true));
        var failure=await Assert.ThrowsAnyAsync<Exception>(async()=>await publish.BasicPublishAsync(RabbitMqOptions.EventExchange,envelope.EventType,true,
            RabbitMqEventTransport.Properties(envelope,"forged-publisher"),JsonSerializer.SerializeToUtf8Bytes(envelope,IntegrationEnvelope.Json)));
        Assert.True(failure is RabbitMQ.Client.Exceptions.OperationInterruptedException or RabbitMQ.Client.Exceptions.AlreadyClosedException);
        Assert.Null(await consumer.BasicGetAsync(queue.Name,true));
    }
    private RabbitMqOptions InboxOptions()
    {
        var options=broker.Options();options.InboxEnabled=true;options.InboxQueue="test.billing."+Guid.NewGuid().ToString("N");options.InboxDeadLetterQueue=options.InboxQueue+".dlq";
        options.Bindings=[new(){EventType="test.billing.safe.v1",PayloadVersion=1,ProducerService="test-producer",AuthenticatedUser=options.UserName}];return options;
    }
    private static RabbitMqInboxAdapter Adapter(ServiceProvider provider,RabbitMqOptions options,TimeProvider? clock=null)=>new(
        provider.GetRequiredService<IServiceScopeFactory>(),options,clock??TimeProvider.System,NullLogger<RabbitMqInboxAdapter>.Instance);
    private static ServiceProvider Services(TestDatabase database,HandlerState? state=null,bool intakeFails=false,TimeProvider? clock=null)
    {
        state??=new();var services=new ServiceCollection();services.AddSingleton<TimeProvider>(clock??TimeProvider.System);
        services.AddDbContext<BillingPaymentDbContext>(o=>o.UseNpgsql(database.ConnectionString));
        services.AddScoped<IInboxProcessor,InboxProcessor>();if(intakeFails)services.AddScoped<IInboxProcessor>(_=>new BeforeIntakeFailure());
        services.AddScoped<IIntegrationEventHandler>(p=>new LocalInboxHandler(p.GetRequiredService<BillingPaymentDbContext>()){Fail=state.Fail,Barrier=state.Barrier});
        return services.BuildServiceProvider(new ServiceProviderOptions{ValidateScopes=true});
    }
    private static async Task Publish(IConnection connection,IntegrationEnvelope envelope,string user)
    {
        await using var channel=await connection.CreateChannelAsync(new CreateChannelOptions(true,true));
        await channel.BasicPublishAsync(RabbitMqOptions.EventExchange,envelope.EventType,true,RabbitMqEventTransport.Properties(envelope,user),
            JsonSerializer.SerializeToUtf8Bytes(envelope,IntegrationEnvelope.Json));
    }
    private static IntegrationEnvelope Decode(BasicGetResult message)=>JsonSerializer.Deserialize<IntegrationEnvelope>(message.Body.Span,IntegrationEnvelope.Json)!;
    private static async Task<BasicGetResult> Get(IChannel channel,string queue)
    {
        BasicGetResult? result=null;await Until(async()=>{result=await channel.BasicGetAsync(queue,true);return result is not null;});return result!;
    }
    private static async Task Until(Func<Task<bool>> predicate)
    {using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(25));while(!await predicate())await Task.Delay(100,deadline.Token);}
    private sealed class QueueLease(IChannel channel,string name,string? dlq=null):IAsyncDisposable
    {
        public string Name=>name;
        public static async Task<QueueLease> Open(IChannel channel,string type)
        {
            await RabbitMqConnection.DeclareExchangesAsync(channel,default);var name="test.billing.publish."+Guid.NewGuid().ToString("N");
            await channel.QueueDeclareAsync(name,true,false,false);await channel.QueueBindAsync(name,RabbitMqOptions.EventExchange,type);return new(channel,name);
        }
        public async ValueTask DisposeAsync()
        {if(channel.IsOpen){await channel.QueueDeleteAsync(name,false,false);if(dlq is not null)await channel.QueueDeleteAsync(dlq,false,false);}}
    }
    private sealed class Crash:SaveChangesInterceptor
    {public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data,int result,CancellationToken ct=default)=>throw new InvalidOperationException("controlled post-confirm crash");}
    private sealed class HandlerState
    {public bool Fail;public Func<CancellationToken,Task>? Barrier;public TaskCompletionSource Started=new(TaskCreationOptions.RunContinuationsAsynchronously),Release=new(TaskCreationOptions.RunContinuationsAsynchronously);}
    private sealed class BeforeIntakeFailure:IInboxProcessor
    {public Task<InboxOutcome> DispatchVerifiedAsync(string producer,IntegrationEnvelope envelope,CancellationToken ct)=>throw new InvalidOperationException("controlled database unavailable");}
}