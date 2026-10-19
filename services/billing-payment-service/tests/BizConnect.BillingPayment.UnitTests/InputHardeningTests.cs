using BizConnect.BillingPayment.Domain.Policies;
using Xunit;
namespace BizConnect.BillingPayment.UnitTests;
public sealed class InputHardeningTests
{
    [Theory]
    [InlineData("999", false)] [InlineData("1000", true)] [InlineData("50000000", true)]
    [InlineData("50000001", false)] [InlineData("1000.5", false)] [InlineData("-1", false)]
    public void ConfiguredChargesUseCheckoutAmountRules(string input, bool valid) => Assert.Equal(valid,
        ConfigurationRules.PayableAmount(decimal.Parse(input, System.Globalization.CultureInfo.InvariantCulture)));
}
