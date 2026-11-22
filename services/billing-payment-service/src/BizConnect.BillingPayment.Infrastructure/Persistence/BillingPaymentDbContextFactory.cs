using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BizConnect.BillingPayment.Infrastructure.Persistence;
public sealed class BillingPaymentDbContextFactory : IDesignTimeDbContextFactory<BillingPaymentDbContext>
{
    public BillingPaymentDbContext CreateDbContext(string[] args)
    {
        // No tooling credential fallback and no automatic database migration at startup.
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection") ?? throw new InvalidOperationException("Set ConnectionStrings__DefaultConnection externally for EF tooling.");
        return new BillingPaymentDbContext(new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(connection).Options);
    }
}
