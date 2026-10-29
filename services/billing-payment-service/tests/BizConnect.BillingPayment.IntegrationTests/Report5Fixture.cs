using Microsoft.EntityFrameworkCore;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using BizConnect.Report5;
namespace BizConnect.BillingPayment.IntegrationTests;

public sealed class Report5Fixture : Report5Postgres<BillingPaymentDbContext>
{
    public override BillingPaymentDbContext Open() => new(new DbContextOptionsBuilder<BillingPaymentDbContext>().UseNpgsql(ConnectionString).Options);
    public Report5Api Api() => new(ConnectionString, Report5Api.DirectoryFor("billing-payment-service", "BizConnect.BillingPayment.API"));
}
