using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.BillingPayment.Infrastructure.External;
using BizConnect.BillingPayment.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.Infrastructure.Persistence;
public sealed class BillingPaymentDbContext(DbContextOptions<BillingPaymentDbContext> options) : DbContext(options)
{
    public DbSet<PayoutAccount> PayoutAccounts => Set<PayoutAccount>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceStatusHistory> InvoiceStatusHistories => Set<InvoiceStatusHistory>();
    public DbSet<PaymentIntent> PaymentIntents => Set<PaymentIntent>();
    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();
    public DbSet<PaymentWebhookEvent> PaymentWebhookEvents => Set<PaymentWebhookEvent>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<EventFeeRefund> EventFeeRefunds => Set<EventFeeRefund>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BillingPaymentDbContext).Assembly);
    }

    private void AdvanceInvoiceVersions()
    {
        ChangeTracker.DetectChanges();
        foreach (var entry in ChangeTracker.Entries<Invoice>().Where(entry => entry.State == EntityState.Modified))
        {
            // Compare the original version in UPDATE; advance only in the persisted mutation.
            entry.Property(invoice => invoice.Version).CurrentValue = checked(entry.Property(invoice => invoice.Version).OriginalValue + 1);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AdvanceInvoiceVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        AdvanceInvoiceVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
