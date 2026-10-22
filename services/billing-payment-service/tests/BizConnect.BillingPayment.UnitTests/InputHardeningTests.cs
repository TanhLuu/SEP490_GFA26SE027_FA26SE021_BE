using BizConnect.BillingPayment.Domain.Policies;
using Xunit;
namespace BizConnect.BillingPayment.UnitTests;
public sealed class InputHardeningTests
{
    [Fact]
    public void ConfiguredChargesUseCheckoutAmountRules()
    {
        (decimal Amount, bool Valid)[] cases = [(999m, false), (1000m, true), (50000000m, true),
            (50000001m, false), (1000.5m, false), (-1m, false)];
        Assert.Multiple(cases.Select(item => (Action)(() =>
            Assert.Equal(item.Valid, ConfigurationRules.PayableAmount(item.Amount)))).ToArray());
    }
}
