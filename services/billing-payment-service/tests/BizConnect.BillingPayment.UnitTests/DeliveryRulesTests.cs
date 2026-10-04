using System.Text.Json;
using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using Xunit;
namespace BizConnect.BillingPayment.UnitTests;
public sealed class DeliveryRulesTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-10-04T01:00:37Z");
    /* Named assertion step retained by RiskWorkflows.cs. */ public void Envelope_PreservesEightFieldsAndRejectsMalformedOrOversizedContracts()
    {
        var row = new OutboxMessage { EventId=Guid.NewGuid(), EventType="billing.invoice.status_changed.v1",
            PayloadVersion=1, OccurredAt=Now, AggregateType="Invoice", AggregateId=Guid.NewGuid(), Payload="{\"invoiceId\":\"safe\"}" };
        var envelope=IntegrationEnvelope.From(row);
        var json=JsonSerializer.SerializeToElement(envelope,IntegrationEnvelope.Json);
        Assert.Equal(8,json.EnumerateObject().Count()); Assert.Equal(row.EventId,json.GetProperty("eventId").GetGuid());
        Assert.Equal("billing-payment-service",envelope.ProducerService); Assert.Equal(row.PayloadVersion,envelope.PayloadVersion);
        foreach(var bad in new[]{envelope with{EventId=Guid.Empty},envelope with{EventType="bad\nheader"},
            envelope with{ProducerService=""},envelope with{PayloadVersion=0},envelope with{OccurredAt=Now.ToOffset(TimeSpan.FromHours(7))},
            envelope with{Payload=JsonSerializer.SerializeToElement(new {value=new string('x',65537)})}})
            Assert.Throws<BillingException>(()=>bad.Validate());
        Assert.Throws<JsonException>(()=>JsonSerializer.Deserialize<IntegrationEnvelope>(
            JsonSerializer.Serialize(envelope,IntegrationEnvelope.Json).TrimEnd('}')+",\"role\":\"SUPER_ADMIN\"}",IntegrationEnvelope.Json));
        foreach(var type in new[]{"billing.membership_fee.invoice_issued.v1","billing.invoice.status_changed.v1","billing.refund.status_changed.v1",DeliveryRules.ReminderDue})
        { Assert.True(DeliveryRules.SupportedOutbox(type,1)); Assert.False(DeliveryRules.SupportedOutbox(type,2)); }
        Assert.False(DeliveryRules.SupportedOutbox("invented",1));
        var deep=string.Concat(Enumerable.Repeat("{\"nested\":",24))+"{}"+new string('}',24);
        using var document=JsonDocument.Parse(deep);
        Assert.Throws<BillingException>(()=>(envelope with{Payload=document.RootElement.Clone()}).Validate());
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public void Backoff_IsBoundedAndLegacyMetadataDoesNotBreakRecovery()
    {
        var retry=new RetrySettings(8,2,300);
        Assert.Equal(Now.AddSeconds(2),retry.Next(Now,1)); Assert.Equal(Now.AddSeconds(4),retry.Next(Now,2));
        Assert.Equal(Now.AddSeconds(300),retry.Next(Now,30));
        Assert.Equal(Now,DeliveryRules.NextAttempt(DeliveryRules.Failure("BROKER_UNAVAILABLE",Now)));
        foreach(var old in new string?[]{null,"raw legacy error","{}","null","[]","{\"nextAttemptAt\":\"bad\"}"})
            Assert.Null(DeliveryRules.NextAttempt(old));
        foreach(var invalid in new[]{new RetrySettings(0),new RetrySettings(31),new RetrySettings(8,0),new RetrySettings(8,60,2)})
            Assert.Throws<BillingException>(invalid.Validate);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public void Reminder_RequiresOutstandingStatusBalanceAndReachedSchedule()
    {
        var invoice=new Invoice{InvoiceId=Guid.NewGuid(),TotalAmount=100,PaidAmount=40,DueAt=Now};
        var reminder=new PaymentReminder{ScheduledAt=Now,Status=ReminderStatus.SCHEDULED};
        foreach(var status in Enum.GetValues<InvoiceStatus>())
        {
            invoice.Status=status;
            Assert.Equal(status is InvoiceStatus.ISSUED or InvoiceStatus.OVERDUE or InvoiceStatus.PARTIALLY_PAID,
                DeliveryRules.ReminderEligible(invoice,reminder,Now));
        }
        invoice.Status=InvoiceStatus.ISSUED;invoice.PaidAmount=100;
        Assert.False(DeliveryRules.Outstanding(invoice));invoice.PaidAmount=110;Assert.False(DeliveryRules.Outstanding(invoice));
        invoice.PaidAmount=0;reminder.ScheduledAt=Now.AddSeconds(1);Assert.False(DeliveryRules.ReminderEligible(invoice,reminder,Now));
        reminder.ScheduledAt=Now;reminder.Status=ReminderStatus.TRIGGERED;Assert.False(DeliveryRules.ReminderEligible(invoice,reminder,Now));
        Assert.Equal(DeliveryRules.OverdueId(invoice),DeliveryRules.OverdueId(invoice));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public void ScheduledWindow_UsesUtcGridAndStableBatchIdWithoutInventingCadence()
    {
        var a=DeliveryRules.Window(Now,60,3600);var b=DeliveryRules.Window(Now.AddSeconds(10),60,3600);
        Assert.Equal(a,b);Assert.Equal(DateTimeOffset.Parse("2026-10-04T01:00:00Z"),a.End);
        Assert.Equal(TimeSpan.FromHours(1),a.End-a.Start);Assert.NotEqual(a.BatchId,DeliveryRules.Window(Now.AddMinutes(1),60,3600).BatchId);
        Assert.Equal(a,DeliveryRules.Window(Now.ToOffset(TimeSpan.FromHours(7)),60,3600));
        foreach(var pair in new[]{(0,3600),(59,3600),(60,59),(60,32*86400)})
            Assert.Throws<BillingException>(()=>DeliveryRules.Window(Now,pair.Item1,pair.Item2));
    }
}
