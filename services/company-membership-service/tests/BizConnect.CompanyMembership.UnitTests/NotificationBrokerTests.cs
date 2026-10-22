using System.Text.Json;
using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Infrastructure.Delivery;
using BizConnect.Tenancy;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using System.Reflection;
using Xunit;

namespace BizConnect.CompanyMembership.UnitTests;

public sealed class NotificationBrokerTests
{
    public class ChannelProbe : DispatchProxy
    {
        public bool? Requeue;
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal("BasicNackAsync", targetMethod!.Name);
            Requeue = (bool)args![2]!;
            return ValueTask.CompletedTask;
        }
    }
    private sealed class MissingSchema : ITenantSchemaLookup
    {
        public string? ReadySchema(Guid tenantId) => null;
        public ValueTask<string?> ReadySchemaAsync(Guid tenantId, CancellationToken ct) => ValueTask.FromResult<string?>(null);
        public Task<IReadOnlyList<Guid>> ReadyTenantsAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
    }

    [Fact]
    public async Task Issued_event_for_unready_association_is_requeued_even_after_prior_redelivery()
    {
        var now = DateTimeOffset.UtcNow; var invoice = Guid.NewGuid(); var id = Guid.NewGuid();
        var payload = new MembershipInvoiceIssuedV1(invoice, "INV-TEST", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1000, "ISSUED", now, null);
        var body = JsonSerializer.SerializeToUtf8Bytes(new { eventId = id, eventType = BillingInvoiceIssuedHandler.EventType, payloadVersion = 1,
            occurredAt = now, producerService = "billing-payment-service", aggregateType = "Invoice", aggregateId = invoice, payload },
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var properties = new BasicProperties { ContentType = "application/json", ContentEncoding = "utf-8", UserId = "billing-tests",
            MessageId = id.ToString("D"), Type = BillingInvoiceIssuedHandler.EventType };
        using var services = new ServiceCollection().AddSingleton(new TenantSchemaSettings(TenantStorageMode.Isolated))
            .AddSingleton<ITenantSchemaLookup, MissingSchema>().BuildServiceProvider();
        var consumer = new BillingInboxConsumer(services.GetRequiredService<IServiceScopeFactory>(),
            new RabbitMqOptions { BillingPublisherUser = "billing-tests" }, TimeProvider.System, NullLogger<BillingInboxConsumer>.Instance);
        var channel = DispatchProxy.Create<IChannel, ChannelProbe>();
        await consumer.ReceiveAsync(channel, body, properties, properties.Type, 1, true, default);
        Assert.True(((ChannelProbe)(object)channel).Requeue);
    }
    private sealed class Billing(BillingInvoiceReference invoice) : IBillingMembershipFeeClient
    {
        public int Reads;
        public Task<BillingInvoiceReference?> FindBySourceAsync(Guid tenant,Guid source,CancellationToken ct)
        { Reads++; Assert.Equal(invoice.TenantId,tenant);Assert.Equal(invoice.SourceId,source);return Task.FromResult<BillingInvoiceReference?>(invoice); }
        public Task<BillingInvoiceReference> CreateAsync(MembershipFeeInvoiceRequestV1 request,CancellationToken ct) => throw new InvalidOperationException();
    }
    private sealed class Environment(string name="Testing") : IHostEnvironment
    {
        public string EnvironmentName {get;set;}=name;
        public string ApplicationName {get;set;}="broker-tests";
        public string ContentRootPath {get;set;}=AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider {get;set;}=new NullFileProvider();
    }

    [Fact]
    public async Task Issued_receipt_is_verified_idempotent_and_never_treated_as_payment()
    {
        var now=DateTimeOffset.UtcNow;var tenant=Guid.NewGuid();var company=Guid.NewGuid();var source=Guid.NewGuid();var invoice=Guid.NewGuid();
        var payload=new MembershipInvoiceIssuedV1(invoice,"INV-TEST",source,tenant,company,1000,"ISSUED",now,now.AddDays(1));
        var message=new BillingInvoiceEvent(Guid.NewGuid(),BillingInvoiceIssuedHandler.EventType,1,JsonSerializer.Serialize(payload),now);
        var store=new MembershipBenefitTests.Store();
        var billing=new Billing(new(invoice,tenant,"MEMBERSHIP_FEE",source,"COMPANY",company,"TENANT",tenant,payload.DueAt,"PAID"));
        var handler=new BillingInvoiceIssuedHandler(store,billing,TimeProvider.System);
        var first=await handler.HandleAsync(message,default);var replay=await handler.HandleAsync(message,default);
        Assert.True(first.Processed);Assert.False(first.Duplicate);Assert.True(replay.Processed);Assert.True(replay.Duplicate);
        Assert.Equal(1,billing.Reads);Assert.IsType<InboxMessage>(Assert.Single(store.Rows));
        Assert.Equal("EVENT_ID_CONFLICT",(await handler.HandleAsync(message with {Payload=JsonSerializer.Serialize(payload with {TotalAmount=2000})},default)).ErrorCode);
        var body=JsonSerializer.SerializeToUtf8Bytes(new {eventId=message.EventId,eventType=message.EventType,payloadVersion=1,occurredAt=now,
            producerService="billing-payment-service",aggregateType="Invoice",aggregateId=invoice,payload},new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var properties=new BasicProperties {ContentType="application/json",ContentEncoding="utf-8",UserId="billing-tests",MessageId=message.EventId.ToString("D"),Type=message.EventType};
        Assert.NotNull(BillingBrokerContract.Validate(body,properties,message.EventType,"billing-tests"));
        Assert.Null(BillingBrokerContract.Validate(body,properties,message.EventType,"other-user"));
    }

    [Fact]
    public async Task Disabled_transport_does_not_connect_and_enabled_transport_rejects_cross_tenant_or_unsafe_tls()
    {
        var settings=new Dictionary<string,string?>();var config=new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        await using(var disabled=new NotificationBrokerPublisher(config,new Environment()))
            Assert.False(await disabled.TryPublishAsync(Guid.NewGuid(),Guid.NewGuid(),"IN_APP",new {},default));
        config["NotificationBroker:Enabled"]="true";
        await using var enabled=new NotificationBrokerPublisher(config,new Environment());
        using(TenantData.ForTenant(Guid.NewGuid()))
            Assert.Equal("NOTIFICATION_BROKER_TENANT_MISMATCH",(await Assert.ThrowsAsync<InvalidOperationException>(()=>enabled.TryPublishAsync(Guid.NewGuid(),Guid.NewGuid(),"IN_APP",new {},default))).Message);
        config["RabbitMQ:HostName"]="localhost";config["RabbitMQ:VirtualHost"]="test";config["RabbitMQ:UserName"]="service-tests";
        config["RabbitMQ:Password"]="disposable-only";config["RabbitMQ:TlsEnabled"]="false";
        Assert.Throws<InvalidOperationException>(()=>NotificationBrokerPublisher.Factory(config,new Environment("Production"),"tests"));
    }
}
