using System.Net.Security;
using System.Text.Json;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using Microsoft.Extensions.Configuration;
using Xunit;
namespace BizConnect.BillingPayment.UnitTests;
public sealed class RabbitMqPolicyTests
{
    private static RabbitMqOptions Options()=>new(){Enabled=true,HostName="broker.example.invalid",Port=5671,VirtualHost="billing",
        UserName="billing-publisher",Password="unit-placeholder-not-a-real-secret",TlsServerName="broker.example.invalid"};
    /* Named assertion step retained by RiskWorkflows.cs. */ public void Options_RequireExternalSecretsTlsAndExactInboundIdentityBindings()
    {
        var options=Options();Assert.True(options.Valid("Production"));
        var factory=options.Factory();Assert.True(factory.Ssl.Enabled);Assert.Equal(SslPolicyErrors.None,factory.Ssl.AcceptablePolicyErrors);
        Assert.Null(factory.Ssl.CertificateValidationCallback);Assert.True(factory.Ssl.CheckCertificateRevocation);
        Assert.Equal(options.HostName,factory.HostName);Assert.Equal(options.Port,factory.Port);Assert.Equal(options.UserName,factory.UserName);
        options.TlsEnabled=false;Assert.False(options.Valid("Production"));Assert.True(options.Valid("Development"));Assert.True(options.Valid("Testing"));
        options.UserName="guest";Assert.False(options.Valid("Development"));options.UserName="billing-publisher";
        options.Password="";Assert.False(options.Valid("Development"));options.Password="placeholder";
        options.InboxEnabled=true;Assert.False(options.Valid("Development"));
        options.InboxQueue="unit.billing";options.InboxDeadLetterQueue="unit.billing.dlq";
        options.Bindings=[new(){EventType="company.event.v1",PayloadVersion=1,ProducerService="company",AuthenticatedUser="company-publisher"}];
        Assert.True(options.Valid("Development"));options.Bindings[0].EventType="#";Assert.False(options.Valid("Development"));
        options.Enabled=false;Assert.False(options.Valid("Development"));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public void Envelope_MapsPersistentPropertiesAndRejectsUntrustedOrMalformedBrokerInput()
    {
        var envelope=new IntegrationEnvelope(Guid.NewGuid(),"company.event.v1",1,DateTimeOffset.UtcNow,"company","Membership",
            Guid.NewGuid(),JsonSerializer.Deserialize<JsonElement>("{\"safe\":true}"));
        var properties=RabbitMqEventTransport.Properties(envelope,"company-publisher");
        Assert.Equal(envelope.EventId.ToString("D"),properties.MessageId);Assert.Equal(envelope.EventType,properties.Type);
        Assert.True(properties.Persistent);Assert.Equal(envelope.OccurredAt.ToUnixTimeSeconds(),properties.Timestamp.UnixTime);
        var binding=new RabbitMqBinding{EventType=envelope.EventType,PayloadVersion=1,ProducerService="company",AuthenticatedUser="company-publisher"};
        var bytes=JsonSerializer.SerializeToUtf8Bytes(envelope,IntegrationEnvelope.Json);
        Assert.NotNull(RabbitMqInboxAdapter.Validate(bytes,properties,envelope.EventType,[binding]));
        properties.UserId="untrusted";Assert.Null(RabbitMqInboxAdapter.Validate(bytes,properties,envelope.EventType,[binding]));
        properties.UserId="company-publisher";Assert.Null(RabbitMqInboxAdapter.Validate(bytes,properties,"wrong.routing.key",[binding]));
        binding.PayloadVersion=2;Assert.Null(RabbitMqInboxAdapter.Validate(bytes,properties,envelope.EventType,[binding]));binding.PayloadVersion=1;
        Assert.Null(RabbitMqInboxAdapter.Validate("{}"u8.ToArray(),properties,envelope.EventType,[binding]));
        Assert.Null(RabbitMqInboxAdapter.Validate(new byte[70001],properties,envelope.EventType,[binding]));
        properties.MessageId=Guid.NewGuid().ToString();Assert.Null(RabbitMqInboxAdapter.Validate(bytes,properties,envelope.EventType,[binding]));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public void Configuration_InvalidValuesFailClosedWithoutLeakingOrInventingDefaults()
    {
        var missing=RabbitMqOptions.Read(new ConfigurationBuilder().Build());Assert.False(missing.Enabled);Assert.False(missing.Valid("Production"));
        var invalid=RabbitMqOptions.Read(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>
            {["RabbitMQ:Enabled"]="true",["RabbitMQ:Port"]="invalid"}).Build());
        Assert.True(invalid.Enabled);Assert.False(invalid.Valid("Development"));
        Assert.DoesNotContain("Password",invalid.ToString()!);
    }
}