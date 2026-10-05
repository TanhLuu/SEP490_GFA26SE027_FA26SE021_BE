using BizConnect.BillingPayment.Application.Configuration;
using BizConnect.BillingPayment.Domain.Policies;
using Xunit;

namespace BizConnect.BillingPayment.UnitTests;

public sealed class ConfigurationRulesTests
{
    /* Named assertion step retained by RiskWorkflows.cs. */
    public void EffectivePeriodsAndMetadata_EnforceControlledFinancialContract()
    {
        var now=new DateTimeOffset(2026,1,1,0,0,0,TimeSpan.Zero);
        Assert.True(ConfigurationRules.Overlaps(now,null,now.AddYears(1),null));
        Assert.False(ConfigurationRules.Overlaps(now,now.AddDays(1),now.AddDays(1),null));
        Assert.True(ConfigurationRules.Overlaps(now,now.AddDays(2),now.AddDays(1),now.AddDays(3)));
        Assert.True(ConfigurationRules.Amount(1.01m));
        Assert.False(ConfigurationRules.Amount(0));Assert.False(ConfigurationRules.Amount(-1));Assert.False(ConfigurationRules.Amount(1.001m));
        Assert.True(ConfigurationRules.Currency("VND"));Assert.False(ConfigurationRules.Currency("VN"));Assert.False(ConfigurationRules.Currency("vnd"));
        Assert.False(ConfigurationRules.Period(now,now));Assert.False(ConfigurationRules.Period(default,null));
        Assert.False(ConfigurationRules.Currency("VND\n"));Assert.False(ConfigurationRules.Destination("merchant\n"));
        Assert.True(ConfigurationRules.Destination("dev-momo-merchant"));
        Assert.False(ConfigurationRules.Destination("""{"secretKey":"not-a-real-secret"}"""));
        Assert.True(ConfigurationRules.SecretReference("secret://development/non-resolving/momo"));
        Assert.False(ConfigurationRules.SecretReference("not-a-reference"));
        Assert.False(ConfigurationRules.SecretReference("vault://user:password@store"));
    }
    /* Named assertion step retained by RiskWorkflows.cs. */
    public void ActorScope_RequiresVerifiedSystemAssociationContext()
    {
        var tenant=Guid.NewGuid();var actor=new BillingActor();
        Assert.Equal(401,Assert.Throws<BillingException>(()=>actor.Association(tenant)).Status);
        actor.SetVerifiedIdentity(new(Guid.NewGuid(),"ASSOCIATION_ADMIN","SYSTEM","TENANT",tenant));
        actor.Association(tenant);actor.ChannelReader();
        Assert.Equal(403,Assert.Throws<BillingException>(()=>actor.Association(Guid.NewGuid())).Status);
        foreach(var role in new[]{"BUSINESS_OWNER","CUSTOM","SUPER_ADMIN"})
        {
            actor.SetVerifiedIdentity(new(Guid.NewGuid(),role,role=="CUSTOM"?"CUSTOM":"SYSTEM",role=="SUPER_ADMIN"?"PLATFORM":"TENANT",tenant));
            Assert.Equal(403,Assert.Throws<BillingException>(()=>actor.Association(tenant)).Status);
        }
    }
}