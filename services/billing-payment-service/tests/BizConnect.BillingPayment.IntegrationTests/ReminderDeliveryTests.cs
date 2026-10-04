using System.Text.Json;
using BizConnect.BillingPayment.Application.Delivery;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Delivery;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;
namespace BizConnect.BillingPayment.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class ReminderDeliveryTests(PostgreSqlFixture fixture)
{
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Reminder_StatusBalanceAndTimingMatrixEnqueuesOnlyOutstandingOccurrences()
    {
        await using var database=await fixture.CreateDatabaseAsync();await using var db=database.OpenContext();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        var invoices=Enum.GetValues<InvoiceStatus>().Select(status=>DeliveryArrange.Invoice(clock.Now,status,status is InvoiceStatus.PAID or InvoiceStatus.REFUNDED?500000:0)).ToList();
        var zero=DeliveryArrange.Invoice(clock.Now,InvoiceStatus.ISSUED,500000);var over=DeliveryArrange.Invoice(clock.Now,InvoiceStatus.ISSUED,600000);
        var future=DeliveryArrange.Invoice(clock.Now,due:clock.Now.AddDays(1));invoices.AddRange([zero,over,future]);db.AddRange(invoices);
        foreach(var invoice in invoices)db.Add(new PaymentReminder{PaymentReminderId=Guid.NewGuid(),InvoiceId=invoice.InvoiceId,ReminderType=ReminderType.DUE,
            ScheduledAt=invoice==future?clock.Now.AddDays(1):clock.Now.AddMinutes(-1),Status=ReminderStatus.SCHEDULED});
        await db.SaveChangesAsync();var before=JsonSerializer.Serialize(await db.Invoices.AsNoTracking().OrderBy(x=>x.InvoiceId).ToArrayAsync());
        // Three explicit DUE rows and three objectively overdue occurrences.
        Assert.Equal(6,await new ReminderProcessor(db,clock).RunAsync(100,default));
        Assert.Equal(0,await new ReminderProcessor(db,clock).RunAsync(100,default));
        var events=await db.OutboxMessages.ToArrayAsync();Assert.Equal(6,events.Length);
        foreach(var row in events)
        {
            Assert.Equal(DeliveryRules.ReminderDue,row.EventType);Assert.Equal(1,row.PayloadVersion);Assert.Equal(OutboxStatus.PENDING,row.Status);
            using var payload=JsonDocument.Parse(row.Payload);Assert.Equal("VND",payload.RootElement.GetProperty("currency").GetString());
            Assert.True(payload.RootElement.GetProperty("remainingAmount").GetDecimal()>0);
            Assert.DoesNotContain("secret",row.Payload,StringComparison.OrdinalIgnoreCase);Assert.DoesNotContain("email",row.Payload,StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(before,JsonSerializer.Serialize(await db.Invoices.AsNoTracking().OrderBy(x=>x.InvoiceId).ToArrayAsync()));
        Assert.Equal(ReminderStatus.SCHEDULED,(await db.PaymentReminders.SingleAsync(x=>x.InvoiceId==future.InvoiceId)).Status);
        Assert.Equal(6,await db.PaymentReminders.CountAsync(x=>x.Status==ReminderStatus.TRIGGERED));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Reminder_TwoInstancesAndRetryCreateOneLogicalOverdueEvent()
    {
        await using var database=await fixture.CreateDatabaseAsync();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        await using var a=database.OpenContext();await using var b=database.OpenContext();var invoice=DeliveryArrange.Invoice(clock.Now);
        a.Add(invoice);await a.SaveChangesAsync();
        var results=await Task.WhenAll(new ReminderProcessor(a,clock).RunAsync(20,default),new ReminderProcessor(b,clock).RunAsync(20,default));
        Assert.Equal(1,results.Sum());Assert.Equal(0,await new ReminderProcessor(a,clock).RunAsync(20,default));
        var reminder=await a.PaymentReminders.SingleAsync();Assert.Equal(DeliveryRules.OverdueId(invoice),reminder.PaymentReminderId);
        Assert.Equal(ReminderStatus.TRIGGERED,reminder.Status);Assert.NotNull(reminder.TriggeredAt);
        Assert.Equal(DeliveryRules.Id("reminder-event:"+reminder.PaymentReminderId.ToString("D")),(await a.OutboxMessages.SingleAsync()).EventId);
        Assert.Equal(InvoiceStatus.ISSUED,(await a.Invoices.SingleAsync()).Status);
    }
    /* Named assertion step retained by RiskWorkflows.cs. */ public async Task Reminder_SaveFailureRollsBackScheduleAndOutboxThenRetrySucceeds()
    {
        await using var database=await fixture.CreateDatabaseAsync();var clock=new DeliveryClock(DateTimeOffset.UtcNow);
        await using(var seed=database.OpenContext()){seed.Add(DeliveryArrange.Invoice(clock.Now));await seed.SaveChangesAsync();}
        await using(var crashing=new BillingPaymentDbContext(new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(database.ConnectionString)
            .AddInterceptors(new FailSecondSave()).Options))
            await Assert.ThrowsAsync<InvalidOperationException>(()=>new ReminderProcessor(crashing,clock).RunAsync(20,default));
        await using var db=database.OpenContext();Assert.Empty(await db.PaymentReminders.ToArrayAsync());Assert.Empty(await db.OutboxMessages.ToArrayAsync());
        Assert.Equal(1,await new ReminderProcessor(db,clock).RunAsync(20,default));Assert.Single(await db.OutboxMessages.ToArrayAsync());
    }
    private sealed class FailSecondSave:SaveChangesInterceptor
    {
        private int count;
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData data,int result,CancellationToken ct=default)
        {if(++count==2)throw new InvalidOperationException("controlled atomic enqueue rollback");return ValueTask.FromResult(result);}
    }
}
