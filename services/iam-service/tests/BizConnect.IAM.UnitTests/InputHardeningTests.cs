using BizConnect.IAM.Application.Common;
using Xunit;
namespace BizConnect.IAM.UnitTests;
public sealed class InputHardeningTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("9012345678")]
    [InlineData("090123456")]
    [InlineData("09012345678")]
    [InlineData("+84901234567")]
    [InlineData("090 1234567")]
    [InlineData("０９０１２３４５６７")]
    public void PhoneCannotBypassProfileValidation(string phone) => Assert.Throws<IamException>(() => AccountValidation.Profile("Business owner", phone));
    [Fact]
    public void PhoneStaysOptionalAndVietnameseNamesStayValid()
    {
        Assert.Null(AccountValidation.Profile("Đặng Văn A", null).Phone);
        Assert.Equal("0901234567", AccountValidation.Profile("Đặng Văn A", " 0901234567 ").Phone);
        Assert.Throws<IamException>(() => AccountValidation.Profile("Name\nHidden", null));
    }
}
