using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.Testing.Integration;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.IntegrationTests;

/// <summary>Disposable billing database after all migrations.</summary>
public sealed class BillingDatabase : IsolatedDatabase<BillingPaymentDbContext>
{
    public override BillingPaymentDbContext Open() => new(new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(ConnectionString).Options);
}
