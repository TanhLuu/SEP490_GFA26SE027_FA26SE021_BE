using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Entities;
using BizConnect.BillingPayment.Domain.Enums;
using BizConnect.BillingPayment.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.BillingPayment.IntegrationTests.Fixtures;

public sealed class BillingTestData(BillingPaymentDbContext db)
{
    // The PAYOS channel row inserted by the MultiProviderPayments migration.
    public static readonly Guid ChannelId=Guid.Parse("7c0b9f1e-5a3d-4c2b-9e61-0d4f2a8b6c01");
    public static readonly Guid TenantId=Guid.Parse("51050000-0000-0000-0000-000000001001");
    public static readonly Guid PackageId=Guid.Parse("51050000-0000-0000-0000-000000002001");
    public static readonly Guid EventId=Guid.Parse("51050000-0000-0000-0000-000000003001");
    public static readonly Guid MembershipRuleId=Guid.Parse("51050000-0000-0000-0000-000000004001");
    public static readonly Guid EventRuleId=Guid.Parse("51050000-0000-0000-0000-000000004002");
    public static readonly Guid ConfigurationId=Guid.Parse("51050000-0000-0000-0000-000000005001");
    private static readonly DateTimeOffset SeedTime=new(2026,1,1,0,0,0,TimeSpan.Zero);

    public async Task SeedAsync(bool isDevelopment,bool enabled,CancellationToken ct)
    {
        if(!isDevelopment || !enabled)return;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(51050000, 1)", ct);
            var channel=await db.PaymentChannels.SingleOrDefaultAsync(x=>x.Code=="PAYOS",ct);
            if(channel is null)
            {
                channel=new PaymentChannel { PaymentChannelId=ChannelId,Code="PAYOS",ProviderCode=PaymentProvider.PAYOS,
                    ChannelType=PaymentChannelType.ONLINE_GATEWAY,DisplayName="PayOS",Status=ActiveStatus.ACTIVE };
                db.PaymentChannels.Add(channel);
                await db.SaveChangesAsync(ct);
            }
            // Existing catalog/configuration/rules remain untouched, including admin status/metadata.
            await Rule(MembershipRuleId,ChargeType.MEMBERSHIP_FEE,PackageId,500000m,BillingCycle.YEARLY,ct);
            await Rule(EventRuleId,ChargeType.EVENT_FEE,EventId,150000m,BillingCycle.ONE_TIME,ct);
            if(!await db.TenantPaymentConfigurations.AnyAsync(x=>x.TenantPaymentConfigurationId==ConfigurationId,ct))
                db.TenantPaymentConfigurations.Add(new TenantPaymentConfiguration { TenantPaymentConfigurationId=ConfigurationId,
                    TenantId=TenantId,PaymentChannelId=channel.PaymentChannelId,DestinationType=DestinationType.MERCHANT_ACCOUNT,
                    DestinationReference="dev-payos-merchant-not-real",SecretReference="secret://development/non-resolving/payos",
                    VerificationMethod=VerificationMethod.WEBHOOK,IsDefault=false,Status=ActiveStatus.INACTIVE,CreatedAt=SeedTime,UpdatedAt=SeedTime });
            await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
    private async Task Rule(Guid id,ChargeType type,Guid source,decimal amount,BillingCycle cycle,CancellationToken ct)
    {
        if(await db.ChargeRules.AnyAsync(x=>x.ChargeRuleId==id || x.TenantId==TenantId && x.ChargeType==type && x.SourceRefId==source,ct))return;
        db.ChargeRules.Add(new ChargeRule { ChargeRuleId=id,TenantId=TenantId,ChargeType=type,SourceRefId=source,Amount=amount,
            BillingCycle=cycle,EffectiveFrom=SeedTime,EffectiveTo=null,Status=ActiveStatus.ACTIVE,CreatedAt=SeedTime });
    }
}
