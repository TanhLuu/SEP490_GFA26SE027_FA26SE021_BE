using BizConnect.IAM.Application.Common;
using Xunit;
namespace BizConnect.IAM.UnitTests;
public sealed class InputHardeningTests
{
    [Fact]
    public void PhoneCannotBypassProfileValidation()
    {
        string[] phones = ["abc", "9012345678", "090123456", "09012345678", "+84901234567", "090 1234567", "０９０１２３４５６７"];
        Assert.Multiple(phones.Select(phone => (Action)(() =>
            Assert.Throws<IamException>(() => AccountValidation.Profile("Business owner", phone)))).ToArray());
    }
    [Fact]
    public void PhoneStaysOptionalAndVietnameseNamesStayValid()
    {
        Assert.Null(AccountValidation.Profile("Đặng Văn A", null).Phone);
        Assert.Equal("0901234567", AccountValidation.Profile("Đặng Văn A", " 0901234567 ").Phone);
        Assert.Throws<IamException>(() => AccountValidation.Profile("Name\nHidden", null));
    }
}
